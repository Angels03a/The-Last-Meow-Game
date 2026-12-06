using System;
using System.Diagnostics;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ServerRecovery
    {
        internal const string ExhaustedMessageKey = "Common_ConnectionLostError";
        internal const string ServerFaultExhaustedMessageKey = "Recovery_ServerFaultExhausted";
        internal const string StoppedMessageKey = "Recovery_StoppedByUser";

        private static readonly ILog _log = LogManager.GetLogger(typeof(ServerRecovery));
        private readonly SessionState _session;
        private readonly Stopwatch _clock;
        private readonly ServerRecoveryState _state;
        private readonly RecoveryContextConnection _contextConnection;
        private readonly MatchRecovery _matchRecovery;
        private readonly Action _restoreSecondaryLinks;
        private readonly Action<string> _endSession;

        internal ServerRecovery(SessionState session, Stopwatch clock, ServerRecoveryState state,
            RecoveryContextConnection contextConnection, MatchRecovery matchRecovery, Action restoreSecondaryLinks,
            Action<string> endSession)
        {
            _session = session;
            _clock = clock;
            _state = state;
            _contextConnection = contextConnection;
            _matchRecovery = matchRecovery;
            _restoreSecondaryLinks = restoreSecondaryLinks;
            _endSession = endSession;
        }

        internal void RequestVerification()
        {
            long now = _clock.ElapsedMilliseconds;

            if (!_session.HasSession)
            {
                _log.Debug("Se ignoró una falla de comunicación sin sesión activa.");
            }
            else if (_state.Phase == ServerRecoveryPhase.Restoring)
            {
                EvaluateElapsedTime(now);
                if (_state.TryReturnToRecovering(now))
                {
                    _log.Warn("Falló un enlace durante la restauración; continúa la recuperación en el mismo plazo.");
                }
            }
            else if (_state.TryStartVerification(now))
            {
                _log.Info("Se detectó una falla de comunicación; se verificará la disponibilidad del servidor.");
            }
        }

        internal bool Advance(long now)
        {
            bool isHoldingCommunication = _state.IsHoldingCommunication;

            if (_state.IsActive)
            {
                EvaluateElapsedTime(now);
                CompleteRestorationIfReady();
                BeginProbeIfDue(now);
                _state.TryRefreshCountdown(now);
            }

            return isHoldingCommunication || _state.IsHoldingCommunication;
        }

        internal void Continue()
        {
            if (_state.TryContinue(_clock.ElapsedMilliseconds))
            {
                _log.InfoFormat("El usuario decidió seguir esperando; inicia la ventana {0} de recuperación general.",
                    _state.Window);
            }
            else
            {
                _log.Info("Se ignoró la decisión de continuar: la recuperación general ya no admite extensiones.");
            }
        }

        internal void Stop()
        {
            if (_state.TryCancel())
            {
                _log.Warn("El usuario detuvo la recuperación general; se cerrará la sesión local.");
                _endSession(StoppedMessageKey);
            }
        }

        internal void Reset()
        {
            _state.Reset();
        }

        private void EvaluateElapsedTime(long now)
        {
            if (_state.HasFirstWindowElapsed(now))
            {
                AbandonUnrecoveredMatch();
            }

            if (_state.Evaluate(now))
            {
                HandleElapsedTime();
            }
        }

        private void CompleteRestorationIfReady()
        {
            bool isRestorationFinished = _state.Phase == ServerRecoveryPhase.Restoring
                && !_matchRecovery.IsRestorePending;

            if (isRestorationFinished && _state.TryCompleteRestoration())
            {
                _log.Info("La sesión está disponible y finalizó la restauración local.");
            }
        }

        private void AbandonUnrecoveredMatch()
        {
            if (_matchRecovery.TryAbandonUnrecoveredMatch(_state.Phase == ServerRecoveryPhase.Restoring))
            {
                _state.MarkMatchContextLost();
                _log.Warn("No fue posible recuperar la partida en la primera ventana; se limpió el contexto local "
                    + "sin abandonar la partida en el servidor.");
            }
        }

        private void HandleElapsedTime()
        {
            if (_state.Phase == ServerRecoveryPhase.Exhausted)
            {
                _log.Warn("Se agotó el plazo máximo de la recuperación general; se cerrará la sesión local.");
                _endSession(GetExhaustedMessageKey());
            }
            else if (_state.Phase == ServerRecoveryPhase.AwaitingDecision)
            {
                _log.WarnFormat("Venció la ventana {0} de recuperación general; se espera la decisión del usuario.",
                    _state.Window);
            }
            else if (_state.Phase == ServerRecoveryPhase.Recovering)
            {
                _log.Warn("La verificación del servidor no respondió a tiempo; inicia la recuperación general.");
            }
        }

        private string GetExhaustedMessageKey()
        {
            string messageKey = ExhaustedMessageKey;

            if (_state.HasServerFault)
            {
                messageKey = ServerFaultExhaustedMessageKey;
            }

            return messageKey;
        }

        private void BeginProbeIfDue(long now)
        {
            if (_state.TryBeginProbe(now, out int probeGeneration))
            {
                string sessionToken = _session.SessionToken;

                bool IsProbeCurrent()
                {
                    bool isSameSession = string.Equals(_session.SessionToken, sessionToken, StringComparison.Ordinal);
                    bool isProbeCurrent = isSameSession
                        && _state.IsCurrentProbe(probeGeneration, _clock.ElapsedMilliseconds);

                    return isProbeCurrent;
                }

                void OnProbeCompleted(SessionRecovery context)
                {
                    CompleteProbe(probeGeneration, context);
                }

                if (!_contextConnection.BeginGetRecoveryContext(sessionToken, IsProbeCurrent, OnProbeCompleted))
                {
                    CompleteProbe(probeGeneration, OperationResultNormalizer.CreateFailure<SessionRecovery>(
                        RecoveryContextConnection.RecoveryConnectionErrorKey));
                }
            }
        }

        private void CompleteProbe(int probeGeneration, SessionRecovery context)
        {
            long now = _clock.ElapsedMilliseconds;
            EvaluateElapsedTime(now);

            if (!_state.TryAcceptProbeResult(probeGeneration, now))
            {
                _log.Info("Se descartó una respuesta de recuperación obsoleta o posterior a su plazo.");
            }
            else if (context.IsSuccess)
            {
                RestoreCommunication(context);
            }
            else if (context.ErrorKey == SessionState.InvalidSessionErrorKey)
            {
                _state.MarkSessionRejected();
                _log.Warn("El servidor confirmó que la sesión ya no es válida; se cerrará la sesión local.");
                _endSession(SessionState.InvalidSessionErrorKey);
            }
            else
            {
                ContinueWithoutServer(context.ErrorKey);
            }
        }

        private void RestoreCommunication(SessionRecovery context)
        {
            bool wasIncidentOpen = _state.IsIncidentOpen;

            if (wasIncidentOpen)
            {
                _log.Info("El servidor respondió y la sesión sigue vigente; se restaurará el contexto de la sesión.");
                _restoreSecondaryLinks();
            }

            _matchRecovery.ApplyDiscoveredContext(context, wasIncidentOpen,
                _state.StartedAt + ServerRecoveryState.WindowMilliseconds);
            _state.MarkReachable(_matchRecovery.IsRestorePending);

            if (_state.Phase == ServerRecoveryPhase.Restoring)
            {
                _log.Info("La pantalla seguirá bloqueada hasta restaurar la sala y la partida.");
            }
        }

        private void ContinueWithoutServer(string errorKey)
        {
            bool wasVerifying = _state.Phase == ServerRecoveryPhase.Verifying;
            bool isTransportFailure = errorKey == RecoveryContextConnection.RecoveryConnectionErrorKey;

            if (isTransportFailure)
            {
                _state.MarkUnreachable();
            }
            else
            {
                _state.MarkServerFault();
            }

            if (wasVerifying && isTransportFailure)
            {
                _log.Warn("Pérdida general de comunicación: el servidor no respondió a la verificación; "
                    + "inicia la recuperación general.");
            }
            else if (wasVerifying)
            {
                _log.WarnFormat("El servidor respondió con una falla propia ({0}); inicia la recuperación general "
                    + "sin atribuirla a la red.", errorKey);
            }
            else
            {
                _log.InfoFormat("La recuperación general continúa: la consulta no se completó ({0}).", errorKey);
            }
        }
    }
}
