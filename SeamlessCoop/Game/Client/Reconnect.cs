using System;
using GlobalEnums;
using Logger = Hkmp.Logging.Logger;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client;

// HKMultiplayerMOD 999e9563 MultiplayerRunner.UpdateReconnect/CancelReconnect (MIT).
// Keep only the current direct guest login in memory. Never replay an invitation.
internal partial class ClientManager {
    private const int MaxReconnectAttempts = 12;
    private const float ReconnectDelay = 5f;
    private Action _retryJoin;
    private bool _retrying;
    private int _attempt;
    private float _retryAt;

    private void BeginReconnect(Action retry) {
        _retryJoin = retry;
        _attempt = 0;
        _retrying = true;
        _retryAt = 0;
        MonoBehaviourUtil.Instance.OnUpdateEvent += UpdateReconnect;
    }

    private void UpdateReconnect() {
        if (!_retrying) return;
        if (_retryAt == 0) {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Menu_Title" ||
                UIManager.instance.menuState != MainMenuState.MAIN_MENU) return;
            _uiManager.ShowReconnect(CancelReconnect);
            _retryAt = Time.realtimeSinceStartup + ReconnectDelay;
            return;
        }
        if (Time.realtimeSinceStartup < _retryAt) return;
        _retryAt = float.PositiveInfinity;
        Logger.Info($"Reconnecting ({++_attempt}/{MaxReconnectAttempts})");
        _uiManager.ReconnectAttempt(_attempt, MaxReconnectAttempts);
        _retryJoin();
    }

    private void CancelReconnect() {
        if (!_retrying) return;
        if (_attempt != 0) _netClient.Disconnect();
        _retryJoin = null;
        EndReconnect();
        Logger.Info("Reconnect cancelled");
    }

    private void EndReconnect() {
        if (!_retrying) return;
        _retrying = false;
        MonoBehaviourUtil.Instance.OnUpdateEvent -= UpdateReconnect;
        if (!_netClient.IsConnected) _uiManager.CloseReconnect();
    }
}
