// Adapted from HKMultiplayerMOD f982e76b (MIT, Yesid Robayo). See THIRD_PARTY.md.
// PartnerConversations. Relay presentation, never ConversationHeard or PlayerData.
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Hkmp.Networking.Packet.Data;
using HutongGames.PlayMaker.Actions;
using Modding;
using UnityEngine;
using GameText = TeamCherry.Localization.Language;
#if HK_UNITY6
using TMProOld;
#else
using TMPro;
#endif

namespace Hkmp.Game.Client.Entity;

internal sealed partial class PartnerTools {
    private const float IdleTimeout = 12f;
    private const int MaxPage = 60;
    private static readonly Regex PageSplit = new("<page>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex LineBreak = new("<br\\s*/?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AnyTag = new("<[^>]*>", RegexOptions.Compiled);

    private DialogueBox _localBox;
    internal bool LocalDialogueVisible => _localBox && _localBox.isActiveAndEnabled;
    private string _sheet, _key;
    private int _lastSentPage;
    private byte[] _pendingPage;
    private float _nextPage, _refreshPage, _panelAt;
    private ClientPlayerData _speaker;

    // HKMultiplayerMOD PartnerConversations.CloseStrandedBoxes / CloseBoxes
    // (MIT). Keep only the actual native frame that outlived its scene.
    private const float StrandedBoxDelay = 1.5f;
    private PlayMakerFSM _openFrame;
    private DialogueBox _framePage;
    private int _boxScene;
    private float _seenSceneSince;

    internal void NoteOpenBox(PlayMakerFSM frame) {
        _openFrame = frame;
        _framePage = _localBox;
        _boxScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
        _seenSceneSince = 0;
    }

    private void CloseStrandedBox(float now) {
        if (!_openFrame) return;
        if (_openFrame.ActiveStateName != "Box Up") {
            _openFrame = null;
            _framePage = null;
            return;
        }
        if (global::GameManager.instance.IsInSceneTransition ||
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle == _boxScene) return;
        if (_seenSceneSince == 0) _seenSceneSince = now;
        if (now - _seenSceneSince < StrandedBoxDelay) return;

        var frame = _openFrame;
        _openFrame = null;
        if (_framePage) _framePage.HideText();
        _framePage = null;
        if (frame.FsmName == "Box Open YN") {
            var text = HutongGames.PlayMaker.FsmVariables.GlobalVariables.FindFsmGameObject("DialogueTextYN")?.Value;
            var choice = text ? PlayMakerFSM.FindFsmOnGameObject(text, "Dialogue Page Control") : null;
            if (choice && choice.ActiveStateName is not ("Idle" or "Init" or "" or null))
                choice.SendEvent("HERO DAMAGED");
            frame.SendEvent("BOX DOWN YN");
        } else {
            EntityManager.CancelDialoguePage();
            frame.SendEvent(frame.FsmName == "Box Open Dream" ? "BOX DOWN DREAM" : "BOX DOWN");
        }
    }

    private PlayMakerFSM _mushroom;
    private float _leaveAfter;
    private bool _lastLine;

    internal void WitnessMushroom(int station) {
        var actor = GameObject.Find(station == 7 ? "Mr Mushroom NPC (1)" : "Mr Mushroom NPC");
        if (!actor || actor.LocateMyFSM("Control") is not { } control ||
            control.FsmVariables.FindFsmInt("Mushroom State")?.Value != station ||
            actor.LocateMyFSM("Conversation Control")?.FsmVariables.FindFsmInt("Mushroom State")?.Value == station) return;
        _mushroom = control;
        _leaveAfter = Time.unscaledTime + IdleTimeout;
        _lastLine = false;
    }

    private void UpdateMushroom(float now) {
        if (!_mushroom) return;
        var actor = _mushroom.gameObject;
        var dialogue = actor.LocateMyFSM("Conversation Control");
        // A simultaneous speaker keeps their native line, exit and control.
        if (dialogue.FsmVariables.GetFsmInt("Mushroom State").Value != 0) {
            _mushroom = null;
            return;
        }
        if (dialogue.ActiveStateName != "Idle" || HeroController.instance.controlReqlinquished) return;
        var prompt = actor.LocateMyFSM("npc_control");
        if (prompt.ActiveStateName is "Idle" or "In Range" or "In Range Turns") prompt.SetState("Off");
        if (now < _leaveAfter) return;

        var rocket = _mushroom.FsmVariables.GetFsmInt("Mushroom State").Value == 7;
        // Keep the authored audio, animation and particles through Talk
        // Pause. Its outgoing branch opens a second box and regains control.
        if (rocket) _mushroom.Fsm.GetState("Talk Pause").Transitions = [];
        _mushroom.SendEvent(rocket ? "ROCKET" : "LEAVE");
        _mushroom = null;
    }

    internal void AttachDialogue() {
        On.PromptMarker.Show += ShowPrompt;
        On.PromptMarker.Hide += HidePrompt;
        On.DialogueBox.SetConversation += SetConversation;
        On.DialogueBox.ShowPage += ShowPage;
        On.DialogueBox.HideText += HideText;
    }

    private static void ShowPrompt(On.PromptMarker.orig_Show orig, PromptMarker marker) {
        orig(marker);
        ConversationSubtitle.Prompt = marker;
    }

    private static void HidePrompt(On.PromptMarker.orig_Hide orig, PromptMarker marker) {
        orig(marker);
        if (ConversationSubtitle.Prompt == marker) ConversationSubtitle.Prompt = null;
    }

    internal void DetachDialogue() {
        On.PromptMarker.Show -= ShowPrompt;
        On.PromptMarker.Hide -= HidePrompt;
        ConversationSubtitle.Prompt = null;
        On.DialogueBox.SetConversation -= SetConversation;
        On.DialogueBox.ShowPage -= ShowPage;
        On.DialogueBox.HideText -= HideText;
        _openFrame = null;
        _framePage = null;
        ResetDialogue();
    }

    private void ResetDialogue() {
        ClearStage();
        _sentStage = null;
        _clothWitness = null;
        _rescueStage = 0;
        _mushroom = null;
        _localBox = null;
        _lastSentPage = 0;
        _pendingPage = null;
        _nextPage = 0;
        HidePanel();
    }

    private void SetConversation(On.DialogueBox.orig_SetConversation orig, DialogueBox box, string key, string sheet) {
        orig(box, key, sheet);
        _localBox = box;
        // The new actor can reuse a frame before the old one fades.
        if (_openFrame) NoteOpenBox(_openFrame);
        _sheet = sheet;
        _key = key;
        _lastSentPage = 0;
        HidePanel();
    }

    private void ShowPage(On.DialogueBox.orig_ShowPage orig, DialogueBox box, int page) {
        var mesh = ReflectionHelper.GetField<DialogueBox, TextMeshPro>(box, "textMesh");
        var count = mesh ? mesh.textInfo.pageCount : 0;
        orig(box, page);
        if (box != _localBox) return;
        if (page < 1 || page > MaxPage || count > 0 && page > count) {
            SendEnd();
        } else if (page != _lastSentPage) {
            SendPage(page);
        }
    }

    private void HideText(On.DialogueBox.orig_HideText orig, DialogueBox box) {
        orig(box);
        if (_localBox == box) SendEnd();
    }

    private void SendPage(int page) {
        if (string.IsNullOrEmpty(_sheet) || string.IsNullOrEmpty(_key) ||
            _sheet.Length > 64 || _key.Length > 128) return;
        var data = new byte[2 + _sheet.Length + _key.Length];
        data[0] = (byte) page;
        data[1] = (byte) _sheet.Length;
        Encoding.ASCII.GetBytes(_sheet, 0, _sheet.Length, data, 2);
        Encoding.ASCII.GetBytes(_key, 0, _key.Length, data, _sheet.Length + 2);
        _pendingPage = data;
        _lastSentPage = page;
        _refreshPage = Time.unscaledTime + IdleTimeout / 2;
    }

    private void SendEnd() {
        _localBox = null;
        _lastSentPage = 0;
        _pendingPage = new byte[] { 0 };
    }

    private void UpdateDialogue() {
        var now = Time.unscaledTime;
        if (_speaker != null && (!_speaker.IsInLocalScene || now - _panelAt > IdleTimeout)) HidePanel();
        if (_lastSentPage != 0 && now >= _refreshPage) {
            if (!_localBox || !_localBox.isActiveAndEnabled || ReflectionHelper.GetField<DialogueBox, bool>(_localBox, "hidden"))
                SendEnd();
            else SendPage(_lastSentPage);
        }
        CloseStrandedBox(now);
        UpdateStage(now);
        UpdateMushroom(now);
        if (_pendingPage == null || now < _nextPage) return;
        Send(ObservationId.Dialogue, _pendingPage);
        _pendingPage = null;
        _nextPage = now + .08f;
    }

    // Only the native Hero Range starts this performance. A visitor with
    // different prerequisites may have no actor. Never start their dialogue.
    private PlayMakerFSM _clothWitness;

    internal void ClothEmerged(PlayMakerFSM actor) {
        if (actor != _clothWitness) Send(ObservationId.Dialogue, [PartnerData.Stage, PartnerData.ClothEmerge]);
    }

    private void WitnessCloth() {
        var actor = GameObject.Find("Cloth NPC 1");
        if (!actor || actor.LocateMyFSM("Emerge") is not { isActiveAndEnabled: true, ActiveStateName: "Idle" } emerge)
            return;
        _clothWitness = emerge;
        emerge.SendEvent("EMERGE");
    }

    private void OnPage(ClientPlayerData from, byte[] data) {
        if (data[0] == PartnerData.Stage) {
            if (PartnerData.StageRoom(data[1]) != global::GameManager.instance.sceneName) return;
            if (data[1] < PartnerData.TentCues.Length) ShowStage(from, PartnerData.TentCues[data[1]]);
            else if (data[1] == PartnerData.ClothEmerge) WitnessCloth();
            else ShowRitual(from, PartnerData.RitualCues[data[1] - PartnerData.TentCues.Length]);
            return;
        }
        if (data[0] == 0) {
            if (_speaker == from) {
                if (_mushroom && _lastLine) _leaveAfter = 0;
                HidePanel();
            }
            return;
        }
        if (_localBox) return;
        var sheet = Encoding.ASCII.GetString(data, 2, data[1]);
        var key = Encoding.ASCII.GetString(data, 2 + data[1], data.Length - 2 - data[1]);
        if (!GameText.Has(key, sheet)) return;
        var text = PageText(GameText.Get(key, sheet), data[0]);
        if (text.Length == 0) return;
        if (_speaker != from || _spokenLine != (sheet, key)) {
            ShowActor(from, sheet, key);
            _spokenLine = (sheet, key);
        }
        // The speaking Knight inspected the tank. Let the waiting guide
        // enter for the audience. No conversation or mask removal on a page.
        if (sheet == "Quirrel" && key is "QUIRREL_TEACHER_1A" or "QUIRREL_TEACHER_1B" or "QUIRREL_TEACHER_1C")
            Save.SaveChanges.ShowArchiveGuide();
        if (_mushroom && sheet == "Minor NPC" && key.StartsWith("MR_MUSHROOM_", System.StringComparison.Ordinal)) {
            _lastLine = key is "MR_MUSHROOM_EXCUSE" or "MR_MUSHROOM_FINAL";
            _leaveAfter = Time.unscaledTime + IdleTimeout;
        }
        ConversationSubtitle.Show(from.Username, text);
        _speaker = from;
        _panelAt = Time.unscaledTime;
    }

    private (string Sheet, string Key) _spokenLine;
    private PlayMakerFSM _posing;
    private string _endClip;
    private readonly System.Collections.Generic.List<AudioSource> _conversationLoops = new();
    private int _rescueStage;

    // HKMultiplayerMOD LocalConversation.IsTalking and QuestNpcSync.IsNpc
    // (MIT). Match a resolved page to one live local NPC. No remote actor
    // names, state numbers or executable calls. Keep choices and credit local.
    private static bool Listening(PlayMakerFSM control) {
        if (!control || !control.isActiveAndEnabled || control.ActiveStateName != "Idle") return false;
        var npc = PlayMakerFSM.FindFsmOnGameObject(control.gameObject, "npc_control");
        return npc && npc.ActiveStateName != "Convo Start" && npc.FsmVariables.FindFsmBool("Talking")?.Value != true;
    }

    private void ShowActor(ClientPlayerData from, string sheet, string key) {
        PlayMakerFSM control = null;
        HutongGames.PlayMaker.FsmState line = null;
        foreach (var fsm in PlayMakerFSM.FsmList) {
            if (!fsm || fsm.FsmName != "Conversation Control" ||
                fsm.gameObject.scene.name != global::GameManager.instance.sceneName || !Listening(fsm)) continue;
            foreach (var state in fsm.FsmStates) {
                foreach (var cue in state.Actions) {
                    if (cue is not CallMethodProper { Enabled: true, parameters.Length: 2 } start ||
                        start.behaviour.Value != "DialogueBox" || start.methodName.Value != "StartConversation" ||
                        start.parameters[0].GetValue() as string != key || start.parameters[1].GetValue() as string != sheet)
                        continue;
                    // Multiple possible origins must remain caption-only.
                    if (line != null && line != state) {
                        EndPose();
                        return;
                    }
                    control = fsm;
                    line = state;
                }
            }
        }
        if (control != _posing) EndPose();
        if (!control) return;

        // Sly and Bretta share the same irreversible wake performance.
        // Later pages can arrive first, and refreshes must not restart it.
        if (control.gameObject.name is "Sly Dazed" or "Bretta Dazed" &&
            line.Name is "Meet" or "Meet 2" or "Meet 3" or "Meet 4") {
            var stage = line.Name == "Meet" ? 1 : line.Name == "Meet 2" ? 2 : 3;
            if (stage <= _rescueStage) return;
            if (_rescueStage == 0 && control.TryGetComponent<AudioSource>(out var loop)) loop.Stop();
            if (_rescueStage < 2 && stage >= 2) Wake(control);
            _rescueStage = stage;
        } else if (line.Name is "Give 2" or "Give 3" or "Success 2" &&
                   Clip(control, line.Name) is { } pose &&
                   control.TryGetComponent<tk2dSpriteAnimator>(out var animator) && animator.CurrentClip != null) {
            // Sly rises and bows. The Grey Mourner basks before her personal
            // departure. Return to this witness's earlier pose after the page.
            if (!_posing) _endClip = animator.CurrentClip.name;
            _posing = control;
            Action.EntityFsmActions.PlayRemoteClip(control.gameObject, pose);
        } else if (line.Name == "Talk 2" && Clip(control, "Talk 2") != null ||
                   line.Name == "Send Text" && control.Fsm.GetState("Dial Box Down") != null) {
            EndPose();
        } else if (!_posing) {
            // Masked conversation skips both turns. An unmasked speaker
            // plays the voice on the decision, before selecting their page.
            var unmask = control.Fsm.GetState("Unmask Choice");
            var speakingUnmasked = unmask != null && unmask.Transitions.Any(t => t.ToState == line.Name);
            if (unmask == null || speakingUnmasked && control.FsmVariables.FindFsmBool("Unmasked")?.Value == true)
                StartPose(control, from, line.Name);
        }
        if (PlayLineVoice(control, line)) return;
        // Some choices play their voice just before branching to the
        // page. Resolve the direct edge without running its predicates.
        foreach (var choice in control.FsmStates) {
            if (choice.Name is "Convo Choice" or "Meeting Choice" or "Unmask Choice" or "Enough Geo?" &&
                choice.Transitions.Any(t => t.ToState == line.Name) && PlayLineVoice(control, choice)) break;
        }
    }

    private static bool PlayLineVoice(PlayMakerFSM control, HutongGames.PlayMaker.FsmState line) {
        var played = false;
        foreach (var cue in line.Actions) {
            switch (cue) {
                case AudioPlayerOneShot { Enabled: true } voice when voice.spawnPoint.Value == control.gameObject:
                    Action.EntityFsmActions.PlayVoice(voice, false);
                    played = true;
                    break;
                case AudioPlayerOneShotSingle { Enabled: true } single when single.spawnPoint.Value == control.gameObject:
                    Action.EntityFsmActions.PlayVoice(single, false);
                    played = true;
                    break;
            }
        }
        return played;
    }

    // Use only paired owner clips. Never execute the listener's LookUp, a
    // transform change or an animation event that could advance another FSM.
    private static string Clip(PlayMakerFSM control, string name) {
        if (control.Fsm.GetState(name) is not { } state) return null;
        // The last enabled owner action wins, e.g. Salubra's Shop Start
        // supersedes Talk Start in this very same state.
        var actions = state.Actions;
        for (var i = actions.Length - 1; i >= 0; --i) {
            if (actions[i] is Tk2dPlayAnimation { Enabled: true } anim &&
                control.Fsm.GetOwnerDefaultTarget(anim.gameObject) == control.gameObject)
                return anim.clipName.Value;
            if (name == "Give 2" && actions[i] is Tk2dPlayAnimationWithEvents { Enabled: true } rise &&
                control.Fsm.GetOwnerDefaultTarget(rise.gameObject) == control.gameObject)
                return rise.clipName.Value;
        }
        return null;
    }

    private void StartPose(PlayMakerFSM control, ClientPlayerData from, string line) {
        var start = Clip(control, "Hero Anim") ?? Clip(control, "NPC Anim") ?? Clip(control, "Box Up") ??
                    Clip(control, "Anim") ?? Clip(control, "Slug Anim") ?? Clip(control, "Talk Anim");
        var end = Clip(control, "Anim End") ?? Clip(control, "Talk 2") ?? Clip(control, "End Anim");
        if (start == null) {
            start = Clip(control, "Hero Look");
            end = Clip(control, "Talk End");
        }
        if (start == null && Clip(control, "Stop Anim") is { } stop && Clip(control, line) == "Talk") {
            start = "Talk";
            end = stop;
        }
        // Some speakers direct TALK START to a separate animation FSM.
        // Do not send events into a listening Knight's shop or interaction.
        if (start == null && control.Fsm.GetState("Self Anim") != null && from.LiveBody is { } body &&
            PlayMakerFSM.FindFsmOnGameObject(control.gameObject, "Anim Control") is { } motion) {
            var side = body.transform.position.x > control.transform.position.x ? "Right" : "Left";
            start = Clip(motion, "Talk " + side);
            end = Clip(motion, side);
        }
        // Native CheckTargetDirection uses the speaking Knight. Cornifer's
        // negative-scale layout swaps LEFT and RIGHT in Check Direction F.
        if (start == null && control.Fsm.GetState("Check Direction") != null && from.LiveBody is { } speaker) {
            var right = speaker.transform.position.x > control.transform.position.x;
            if (control.transform.lossyScale.x < 0 && control.Fsm.GetState("Check Direction F") != null)
                right = !right;
            start = right ? Clip(control, "Talk R") : Clip(control, "Talk L") ?? Clip(control, "Talk Back");
            end = Clip(control, right ? "Face Right" : "Face Left");
        }
        if (string.IsNullOrEmpty(start) || string.IsNullOrEmpty(end)) return;
        Action.EntityFsmActions.PlayRemoteClip(control.gameObject, start);
        _posing = control;
        _endClip = end;
        // Cornifer and Salubra restart their loops at End. Tuk stops
        // two at Anim and restarts at Idle. Pause only audible local loops.
        if (control.Fsm.GetState("End") is { } finish) {
            foreach (var cue in finish.Actions)
                if (cue is AudioPlay { Enabled: true } play) PauseLoop(control, play.gameObject);
        }
        if (control.Fsm.GetState("Anim") is { } begin) {
            foreach (var cue in begin.Actions)
                if (cue is AudioStop { Enabled: true } stopAudio) PauseLoop(control, stopAudio.gameObject);
        }
    }

    private void PauseLoop(PlayMakerFSM control, HutongGames.PlayMaker.FsmOwnerDefault target) {
        var source = control.Fsm.GetOwnerDefaultTarget(target);
        if (!source || !source.transform.IsChildOf(control.transform) ||
            !source.TryGetComponent<AudioSource>(out var audio) || !audio.loop || !audio.isPlaying) return;
        audio.Pause();
        _conversationLoops.Add(audio);
    }

    private void EndPose() {
        if (Listening(_posing)) {
            Action.EntityFsmActions.PlayRemoteClip(_posing.gameObject, _endClip);
            foreach (var loop in _conversationLoops) {
                if (loop && loop.isActiveAndEnabled) loop.UnPause();
            }
        }
        _conversationLoops.Clear();
        _posing = null;
        _endClip = null;
    }

    private static void Wake(PlayMakerFSM control) {
        Action.EntityFsmActions.PlayRemoteClip(control.gameObject, Clip(control, "Meet 2"));
        PlayActorParticles(control, control.Fsm.GetState("Meet 2"));
    }

    private static void PlayActorParticles(PlayMakerFSM control, HutongGames.PlayMaker.FsmState state) {
        foreach (var cue in state.Actions) {
            if (!cue.Enabled) continue;
            var target = cue switch {
                PlayParticleEmitter emit => emit.gameObject,
                StopParticleEmitter stop => stop.gameObject,
                _ => null
            };
            if (target != null && control.Fsm.GetOwnerDefaultTarget(target) is { } child &&
                child && child.transform.parent == control.transform)
                Action.EntityFsmActions.ApplyNetworkDataFromAction(null, cue);
        }
    }

    private void HidePanel() {
        if (_speaker == null) return;
        _speaker = null;
        EndPose();
        ConversationSubtitle.Hide();
    }

    internal static string PageText(string full, int page) {
        var pages = PageSplit.Split(full ?? "");
        var chosen = pages[System.Math.Max(1, System.Math.Min(page, pages.Length)) - 1];
        chosen = LineBreak.Replace(chosen, "\n");
        return AnyTag.Replace(chosen, "").Trim();
    }
}
