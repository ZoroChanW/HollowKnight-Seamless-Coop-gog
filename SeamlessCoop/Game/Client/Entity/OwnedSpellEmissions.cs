using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker.Actions;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Entity;

// The caster runs the authored release actions. Receivers use their results instead of rolling
// another trajectory or treating a heal animation frame as a second spell cast.
internal sealed class OwnedSpellEmissions : MonoBehaviour {
    private OwnedArea _emission;
    private bool _remote;
    private OwnedContacts.Use _body;
    private static readonly Dictionary<(ushort Owner, uint Activation), GameObject> Flights = new();
    private static readonly HashSet<(ushort Owner, uint Activation)> Finished = new();

    // Only the native cast action collects newly enabled pool objects. Its random origin
    // and velocity are final when OnEnter returns, before the next physics step.
    private static List<SpellFluke> _fling;
    internal static OwnedContacts.Use PelletContact { get; private set; }

    internal static void Register() {
        On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.OnEnter += Fling;
        On.SpellFluke.OnEnable += PelletEnabled;
        On.SpellFluke.DoDamage += PelletHit;
        On.HealthManager.TakeDamage += NativeDamage;
        On.SpellFluke.Burst += PelletBurst;
        On.HutongGames.PlayMaker.Actions.SetScale.OnEnter += AfterScale;
        On.HutongGames.PlayMaker.Actions.SetVelocityAsAngle.OnEnter += AfterVelocity;
        On.HutongGames.PlayMaker.FsmState.OnEnter += EnterState;
        On.HutongGames.PlayMaker.Actions.PlayerDataBoolTest.OnEnter += CasterModifier;
    }

    internal static void Deregister() {
        On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.OnEnter -= Fling;
        On.SpellFluke.OnEnable -= PelletEnabled;
        On.SpellFluke.DoDamage -= PelletHit;
        On.HealthManager.TakeDamage -= NativeDamage;
        On.SpellFluke.Burst -= PelletBurst;
        On.HutongGames.PlayMaker.Actions.SetScale.OnEnter -= AfterScale;
        On.HutongGames.PlayMaker.Actions.SetVelocityAsAngle.OnEnter -= AfterVelocity;
        On.HutongGames.PlayMaker.FsmState.OnEnter -= EnterState;
        On.HutongGames.PlayMaker.Actions.PlayerDataBoolTest.OnEnter -= CasterModifier;
        ClearRoom();
    }

    internal static void ClearRoom() {
        foreach (var flight in Flights.Values) if (flight) Destroy(flight);
        Flights.Clear();
        Finished.Clear();
    }

    internal static void ForgetCaster(ushort owner) {
        foreach (var key in Flights.Keys.Where(key => key.Owner == owner).ToArray()) {
            if (Flights[key]) Destroy(Flights[key]);
            Flights.Remove(key);
        }
    }

    private void OnDisable() {
        _emission = null;
        _body = null;
    }

    internal static OwnedContacts.Use Body(GameObject source) {
        if (!source || !source.transform.parent || !source.transform.parent.TryGetComponent<OwnedSpellEmissions>(out var spell)) return null;
        return spell._body != null && spell._body.Source == source ? spell._body : null;
    }

    internal static OwnedContacts.Use NativeContact(GameObject source) {
        if (!source || !source.TryGetComponent<OwnedSpellEmissions>(out var spell)) return null;
        return spell._body?.Variant >= OwnedContact.Spirit ? spell._body : null;
    }

    internal static OwnedContacts.Use Pellet(GameObject source) =>
        source && source.TryGetComponent<OwnedSpellEmissions>(out var spell) && !spell._remote &&
        spell._body?.Variant is OwnedContact.Pellet or OwnedContact.ShamanPellet ? spell._body : null;

    private static GameObject _nativeFall;
    internal static void ObserveHero(HeroController hero) {
        _nativeFall = hero.transform.Find("Spells/Q Fall Damage").gameObject;
        if (!_nativeFall.GetComponent<OwnedSpellEmissions>()) _nativeFall.AddComponent<OwnedSpellEmissions>();
    }

    private void OnEnable() {
        if (gameObject == _nativeFall && OwnedContacts.SharedSpells) {
            var shaman = PlayerData.instance.GetBool(nameof(PlayerData.equippedCharm_19));
            _body = new OwnedContacts.Use { Activation = OwnedContacts.NextActivation(), Source = gameObject,
                Variant = shaman ? OwnedContact.ShamanFall : OwnedContact.Fall };
        }
    }

    // HealthManager.Hit has already checked its native evasion and directional protection
    // when it calls TakeDamage. Submit only on the casting Knight's simulation of a replica.
    private static void NativeDamage(On.HealthManager.orig_TakeDamage orig, HealthManager target, HitInstance hit) {
        var use = NativeContact(hit.Source);
        if (use != null && Component.HealthManagerComponent.IsHealthReplica(target))
            Component.HealthManagerComponent.RecordOwnedContact(target, use, hit.GetActualDirection(target.transform));
        orig(target, hit);
    }

    internal static GameObject NativeSpellDamager(byte variant) {
        if (variant >= OwnedContact.Fall) return _nativeFall;
        return SpiritCast(variant >= OwnedContact.Shade).GetFirstAction<SpawnObjectFromGlobalPool>("Cast Right").gameObject.Value;
    }

    internal static int NativeSpellDamage(GameObject source, byte variant) {
        var control = FSMUtility.LocateFSM(source, variant >= OwnedContact.Fall ? "Set Damage" : "Fireball Control");
        EntityInitializer.CheckPreProcessFsm(control);
        var settings = control.GetState("Set Damage").Actions.OfType<SetFsmInt>();
        return (variant % 2 == 0 ? settings.Last() : settings.First()).setValue.Value;
    }

    internal static GameObject FlukePrefab(bool upgraded) {
        var parent = HeroController.instance.spellControl
            .GetFirstAction<SpawnObjectFromGlobalPool>(upgraded ? "Fireball 2" : "Fireball 1").gameObject.Value;
        var cast = FSMUtility.LocateFSM(parent, "Fireball Cast");
        EntityInitializer.CheckPreProcessFsm(cast);
        return cast.GetFirstAction<SpawnObjectFromGlobalPool>("Dung R").gameObject.Value;
    }

    internal static void Spawned(SpawnObjectFromGlobalPool action) {
        var obj = action.storeObject.Value;
        var state = action.State.Name;
        if (state is "Dung Cloud" or "Spore Cloud" && action.Fsm == HeroController.instance.spellControl.Fsm) {
            if (OwnedContacts.TracksBossDamage) OwnedDamageSource.BindLocal(obj);
            var position = obj.transform.position;
            OwnedContacts.Emit(new OwnedArea {
                Activation = OwnedContacts.NextActivation(), X = position.x, Y = position.y,
                Kind = state == "Dung Cloud" ? AreaKind.FocusDung : AreaKind.FocusSpore,
                Modified = PlayerData.instance.GetBool(nameof(PlayerData.equippedCharm_34))
            });
        } else if (action.Fsm.Name == "Fireball Cast" && state is "Dung R" or "Dung L") {
            if (!obj.TryGetComponent<OwnedSpellEmissions>(out var spell)) spell = obj.AddComponent<OwnedSpellEmissions>();
            spell._remote = false;
            if (OwnedContacts.TracksBossDamage) OwnedDamageSource.BindLocal(obj);
            spell._emission = new OwnedArea {
                Activation = OwnedContacts.NextActivation(),
                Kind = action.gameObject.Value == FlukePrefab(false) ? AreaKind.FlukeLaunch1 : AreaKind.FlukeLaunch2,
                Modified = PlayerData.instance.GetBool(nameof(PlayerData.equippedCharm_19))
            };
            spell._body = new OwnedContacts.Use {
                Activation = spell._emission.Activation,
                Variant = (byte)(spell._emission.Kind == AreaKind.FlukeLaunch1 ? 4 : 5),
                Source = obj.transform.Find("Damager").gameObject
            };
        }
    }

    private static void Fling(On.HutongGames.PlayMaker.Actions.FlingObjectsFromGlobalPool.orig_OnEnter orig,
        FlingObjectsFromGlobalPool action) {
        if (!OwnedContacts.SharedSpells || action.Fsm.Name != "Fireball Cast" ||
            !action.gameObject.Value || !action.gameObject.Value.GetComponent<SpellFluke>()) {
            orig(action);
            return;
        }
        var pellets = new List<SpellFluke>();
        var previous = _fling;
        _fling = pellets;
        try { orig(action); } finally { _fling = previous; }
        foreach (var pellet in pellets) {
            if (!pellet.TryGetComponent<OwnedSpellEmissions>(out var spell))
                spell = pellet.gameObject.AddComponent<OwnedSpellEmissions>();
            spell._remote = false;
            var modified = Modding.ReflectionHelper.GetField<SpellFluke, int>(pellet, "damage") == 5;
            spell._body = new OwnedContacts.Use { Activation = OwnedContacts.NextActivation(),
                Variant = modified ? OwnedContact.ShamanPellet : OwnedContact.Pellet };
            spell._emission = new OwnedArea { Kind = AreaKind.PelletLaunch, Activation = spell._body.Activation, Modified = modified };
            EmitFlight(spell);
        }
    }

    private static void PelletEnabled(On.SpellFluke.orig_OnEnable orig, SpellFluke pellet) {
        orig(pellet);
        _fling?.Add(pellet);
    }

    private static void PelletHit(On.SpellFluke.orig_DoDamage orig, SpellFluke pellet, GameObject target, int depth, bool burst) {
        if (!pellet.TryGetComponent<OwnedSpellEmissions>(out var spell)) { orig(pellet, target, depth, burst); return; }
        if (spell._remote) return;
        var previous = PelletContact;
        PelletContact = spell._body;
        try { orig(pellet, target, depth, burst); } finally { PelletContact = previous; }
    }

    private static void PelletBurst(On.SpellFluke.orig_Burst orig, SpellFluke pellet) {
        if (pellet.TryGetComponent<OwnedSpellEmissions>(out var spell) && spell._emission != null) {
            if (spell._remote) return;
            var pos = pellet.transform.position;
            OwnedContacts.Emit(spell._emission with { Kind = AreaKind.PelletBurst, X = pos.x, Y = pos.y });
            spell._emission = null;
        }
        orig(pellet);
    }

    // The last native cast action follows FlingObject, spin and rotation, before the next physics step.
    private static void AfterScale(On.HutongGames.PlayMaker.Actions.SetScale.orig_OnEnter orig, SetScale action) {
        orig(action);
        if (action.Fsm.Name != "Fireball Cast" || action.State.Name is not ("Dung R" or "Dung L")) return;
        var obj = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        if (!obj || !obj.TryGetComponent<OwnedSpellEmissions>(out var spell) || spell._emission == null || spell._remote) return;
        EmitFlight(spell);
    }

    private static PlayMakerFSM SpiritCast(bool upgraded) {
        var prefab = HeroController.instance.spellControl.GetFirstAction<SpawnObjectFromGlobalPool>(
            upgraded ? "Fireball 2" : "Fireball 1").gameObject.Value;
        var cast = FSMUtility.LocateFSM(prefab, "Fireball Cast");
        EntityInitializer.CheckPreProcessFsm(cast);
        return cast;
    }

    private static void AfterVelocity(On.HutongGames.PlayMaker.Actions.SetVelocityAsAngle.orig_OnEnter orig, SetVelocityAsAngle action) {
        orig(action);
        if (!OwnedContacts.SharedSpells || action.Fsm.Name != "Fireball Cast" || action.State.Name is not ("Cast Left" or "Cast Right")) return;
        var shot = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
        var spawn = action.Fsm.FsmComponent.GetFirstAction<SpawnObjectFromGlobalPool>(action.State.Name);
        var upgraded = spawn.gameObject.Value == SpiritCast(true).GetFirstAction<SpawnObjectFromGlobalPool>(action.State.Name).gameObject.Value;
        if (!shot.TryGetComponent<OwnedSpellEmissions>(out var spell)) spell = shot.AddComponent<OwnedSpellEmissions>();
        spell._remote = false;
        spell._emission = new OwnedArea { Kind = upgraded ? AreaKind.Shade : AreaKind.Spirit,
            Activation = OwnedContacts.NextActivation(), Modified = PlayerData.instance.GetBool(nameof(PlayerData.equippedCharm_19)) };
        var variant = upgraded ? OwnedContact.Shade : OwnedContact.Spirit;
        spell._body = new OwnedContacts.Use { Activation = spell._emission.Activation, Source = shot,
            Variant = (byte)(variant + (spell._emission.Modified ? 1 : 0)) };
        EmitFlight(spell);
    }

    private static void ApplySpirit(OwnedArea area) {
        var cast = SpiritCast(area.Kind == AreaKind.Shade);
        var direction = area.VelocityX < 0 ? "Cast Left" : "Cast Right";
        var obj = Create(cast.GetFirstAction<SpawnObjectFromGlobalPool>(direction).gameObject.Value, area);
        DisableRemoteDamager(obj);
        var speed = cast.GetFirstAction<SetFsmFloat>(direction);
        var control = FSMUtility.LocateFSM(obj, speed.fsmName.Value);
        control.FsmVariables.GetFsmFloat(speed.variableName.Value).Value = speed.setValue.Value;
        obj.GetComponent<Rigidbody2D>().velocity = new Vector2(area.VelocityX, area.VelocityY);
        Logger.Debug($"[T10] received shot owner={area.Owner} activation={area.Activation} receipt={area.Receipt} object={obj.GetInstanceID()} velocity={area.VelocityX}");
    }

    private static void EmitFlight(OwnedSpellEmissions spell) {
        var body = spell.GetComponent<Rigidbody2D>();
        var t = spell.transform;
        if (spell._emission.SpiritFlight)
            Logger.Debug($"[T10] native shot activation={spell._emission.Activation} object={spell.gameObject.GetInstanceID()} velocity={body.velocity.x}");
        OwnedContacts.Emit(spell._emission with {
            X = t.position.x, Y = t.position.y, VelocityX = body.velocity.x, VelocityY = body.velocity.y,
            Spin = body.angularVelocity, Rotation = t.eulerAngles.z, ScaleX = t.localScale.x, ScaleY = t.localScale.y
        });
    }

    private static void EnterState(On.HutongGames.PlayMaker.FsmState.orig_OnEnter orig, HutongGames.PlayMaker.FsmState state) {
        if (state.Name == "Blow" && state.Fsm.GameObject.TryGetComponent<OwnedSpellEmissions>(out var spell) &&
            !spell._remote && spell._emission != null && OwnedContacts.SharedSpells) {
            var position = spell.transform.position;
            OwnedContacts.Emit(spell._emission with {
                Kind = spell._emission.Kind == AreaKind.FlukeLaunch1 ? AreaKind.FlukeBurst1 : AreaKind.FlukeBurst2,
                X = position.x, Y = position.y
            });
        }
        orig(state);
    }

    private static void CasterModifier(On.HutongGames.PlayMaker.Actions.PlayerDataBoolTest.orig_OnEnter orig,
        PlayerDataBoolTest action) {
        var attack = action.boolName.Value == "equippedCharm_19"
            ? action.Owner.GetComponentInParent<Animation.Effects.RemoteAttackProfile>() : null;
        if (attack) {
            action.Fsm.Event(attack.Grant.CombatModifier ? action.isTrue : action.isFalse);
            action.Finish();
        } else if (action.boolName.Value is "equippedCharm_34" or "equippedCharm_19" &&
            action.Owner.TryGetComponent<OwnedSpellEmissions>(out var spell) && spell._remote && spell._emission != null) {
            action.Fsm.Event(spell._emission.Modified ? action.isTrue : action.isFalse);
            action.Finish();
        } else orig(action);
    }

    private static GameObject Create(GameObject prefab, OwnedArea area) {
        // Install caster data before the native FSM reads charm flags on first activation.
        var staging = new GameObject();
        staging.SetActive(false);
        var obj = Instantiate(prefab, new Vector3(area.X, area.Y), Quaternion.Euler(0, 0, area.Rotation), staging.transform);
        var spell = obj.AddComponent<OwnedSpellEmissions>();
        spell._remote = true;
        spell._emission = area;
        OwnedDamageSource.Bind(obj, area.Owner);
        obj.SetActive(true);
        obj.transform.SetParent(null, true);
        Destroy(staging);
        return obj;
    }

    internal static void Apply(OwnedArea area) {
        if (area.SpiritFlight) {
            ApplySpirit(area);
            return;
        }
        var key = (area.Owner, area.Activation);
        GameObject obj;
        if (!area.Launch && !area.Burst) {
            var state = area.Kind == AreaKind.FocusDung ? "Dung Cloud" : "Spore Cloud";
            obj = Create(HeroController.instance.spellControl.GetFirstAction<SpawnObjectFromGlobalPool>(state).gameObject.Value, area);
        } else {
            if (Finished.Contains(key)) return;
            if (!Flights.TryGetValue(key, out obj) || !obj) {
                if (area.Kind is AreaKind.PelletLaunch or AreaKind.PelletBurst) {
                    if (area.Burst) { Finished.Add(key); return; }
                    var fireball = HeroController.instance.spellControl.GetFirstAction<SpawnObjectFromGlobalPool>("Fireball 1").gameObject.Value;
                    var cast = FSMUtility.LocateFSM(fireball, "Fireball Cast");
                    EntityInitializer.CheckPreProcessFsm(cast);
                    obj = Create(cast.GetFirstAction<FlingObjectsFromGlobalPool>("Flukes").gameObject.Value, area);
                } else obj = CreateCrestFlight(area);
            }
            if (area.Launch) {
                Flights[key] = obj;
                var body = obj.GetComponent<Rigidbody2D>();
                body.velocity = new Vector2(area.VelocityX, area.VelocityY);
                body.angularVelocity = area.Spin;
                obj.transform.localScale = new Vector3(area.ScaleX, area.ScaleY, obj.transform.localScale.z);
            } else {
                Finished.Add(key);
                Flights.Remove(key);
                var body = obj.GetComponent<Rigidbody2D>();
                body.position = new Vector2(area.X, area.Y);
                obj.transform.position = new Vector3(area.X, area.Y, obj.transform.position.z);
                if (area.Kind == AreaKind.PelletBurst) {
                    obj.GetComponent<OwnedSpellEmissions>()._emission = null;
                    Modding.ReflectionHelper.CallMethod(obj.GetComponent<SpellFluke>(), "Burst");
                } else FSMUtility.LocateFSM(obj, "Control").SetState("Blow");
            }
        }
        Logger.Debug($"[T11] applied area owner={area.Owner} activation={area.Activation} receipt={area.Receipt} kind={area.Kind} pos={obj.transform.position} object={obj.GetInstanceID()}");
    }

    private static void DisableRemoteDamager(GameObject source) {
        var damager = FSMUtility.LocateFSM(source, "damages_enemy");
        damager.enabled = false;
        Destroy(damager);
    }

    private static GameObject CreateCrestFlight(OwnedArea area) {
        var obj = Create(FlukePrefab(area.Kind is AreaKind.FlukeLaunch2 or AreaKind.FlukeBurst2), area);
        // Body contacts are measured by the casting Knight. A second native damager here
        // would count both simulations when their physics happen to overlap.
        DisableRemoteDamager(obj.transform.Find("Damager").gameObject);
        // Only the owner's native transition starts the explosion. Keep the native Blow actions,
        // collider lifetime, damage ticker and recycle, including when a peer first sees the burst.
        var control = FSMUtility.LocateFSM(obj, "Control");
        control.Fsm.GlobalTransitions = control.Fsm.GlobalTransitions.Where(t => t.ToState != "Blow").ToArray();
        foreach (var state in control.FsmStates)
            if (state.Transitions.Any(t => t.ToState == "Blow"))
                state.Transitions = state.Transitions.Where(t => t.ToState != "Blow").ToArray();
        return obj;
    }
}
