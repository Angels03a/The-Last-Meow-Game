
using System;
using System.Diagnostics;
using System.ServiceModel;
using System.Windows.Threading;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class ModerationChannel
    {
        private const int ConfirmationTimeoutMilliseconds = 10000;
        private static readonly TimeSpan _sendTimeout = TimeSpan.FromSeconds(5);
        private static readonly ILog _log = LogManager.GetLogger(typeof(ModerationChannel));
        private readonly Dispatcher _dispatcher;
        private readonly Stopwatch _clock;
        private ModerationManagerClient _client;
        private ModerationCallback _callback;
        private ModerationOperation _pendingOperation;
        private long? _confirmationDeadline;

        internal ModerationChannel(Dispatcher dispatcher, Stopwatch clock)
        {
            _dispatcher = dispatcher;
            _clock = clock;
        }

        internal event Action<ModerationOperation, OperationResult> Completed;

        internal bool Send(ModerationOperation operation, string sessionToken,
            Action<ModerationManagerClient, string> send)
        {
            bool wasSent = false;

            bool canStartOperation = _pendingOperation == ModerationOperation.None
                && operation != ModerationOperation.None;
            bool hasOperationInput = !string.IsNullOrWhiteSpace(sessionToken) && send != null;

            if (canStartOperation && hasOperationInput)
            {
                void StartOperation()
                {
                    _pendingOperation = operation;
                    _callback = new ModerationCallback(this);
                    _client = new ModerationManagerClient(new InstanceContext(_callback));
                    ConnectionTimeouts.Open(_client);
                    _client.InnerChannel.OperationTimeout = _sendTimeout;
                    send(_client, sessionToken);
                    _confirmationDeadline = _clock.ElapsedMilliseconds + ConfirmationTimeoutMilliseconds;
                }

                try
                {
                    wasSent = ConnectionSender.TrySend(StartOperation, "enviar la operación de moderación", Close);
                }
                finally
                {
                    if (!wasSent && _pendingOperation != ModerationOperation.None)
                    {
                        Close();
                    }
                }
            }

            return wasSent;
        }

        internal void QueueCompletion(ModerationCallback callback, ModerationOperation operation,
            OperationResult result)
        {
            _dispatcher.BeginInvoke(new Action<ModerationCallback, ModerationOperation, OperationResult>(Complete),
                callback, operation, result);
        }

        internal void CheckTimeout()
        {
            if (_client != null && _confirmationDeadline.HasValue && IsConfirmationUnavailable())
            {
                _log.Warn("El servidor no confirmó la operación de moderación.");
                Complete(_callback, _pendingOperation,
                    new OperationResult { IsSuccess = false, ErrorKey = ErrorMessageHelper.UnexpectedErrorKey });
            }
        }

        internal void Close()
        {
            ModerationManagerClient client = _client;
            _client = null;
            _callback = null;
            _pendingOperation = ModerationOperation.None;
            _confirmationDeadline = null;
            ChannelCloser.Abort(client);
        }

        private void Complete(ModerationCallback callback, ModerationOperation operation, OperationResult result)
        {
            bool isCurrent = callback != null && ReferenceEquals(callback, _callback)
                && IsPendingOperation(operation);

            if (isCurrent)
            {
                OperationResult normalizedResult = NormalizeCompletion(operation, result);
                Close();
                Completed?.Invoke(operation, normalizedResult);
            }
        }

        private static OperationResult NormalizeCompletion(ModerationOperation operation, OperationResult result)
        {
            OperationResult normalizedResult = OperationResultNormalizer.Normalize(
                result, ErrorMessageHelper.UnexpectedErrorKey);

            if (operation == ModerationOperation.GetBlockedPlayers)
            {
                BlockedPlayerList blockedPlayers = normalizedResult as BlockedPlayerList;

                if (blockedPlayers == null || IsSuccessWithoutPlayers(blockedPlayers))
                {
                    string errorKey = normalizedResult.ErrorKey;
                    if (normalizedResult.IsSuccess)
                    {
                        _log.Warn("El servidor devolvió una lista de jugadores bloqueados inválida.");
                        errorKey = ErrorMessageHelper.UnexpectedErrorKey;
                    }

                    normalizedResult = new BlockedPlayerList { IsSuccess = false, ErrorKey = errorKey };
                }
            }

            return normalizedResult;
        }

        private static bool IsSuccessWithoutPlayers(BlockedPlayerList blockedPlayers)
        {
            return blockedPlayers.IsSuccess && blockedPlayers.Players == null;
        }

        private bool IsConfirmationUnavailable()
        {
            return _clock.ElapsedMilliseconds >= _confirmationDeadline.Value || IsClientClosed();
        }

        private bool IsClientClosed()
        {
            return _client.State == CommunicationState.Faulted || _client.State == CommunicationState.Closed;
        }

        private bool IsPendingOperation(ModerationOperation operation)
        {
            return operation == _pendingOperation && operation != ModerationOperation.None;
        }
    }
}