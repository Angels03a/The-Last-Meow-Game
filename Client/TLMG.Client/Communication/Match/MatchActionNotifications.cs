using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchActionNotifications
    {
        private readonly ServerConnectionManager _connection;
        private readonly MatchChannel _channel;

        internal MatchActionNotifications(ServerConnectionManager connection, MatchChannel channel)
        {
            _connection = connection;
            _channel = channel;
        }

        internal event EventHandler<ServerEventArgs<string>> MatchErrorReceived;

        internal event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenCatchResultReceived;

        internal event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenDeadlineResultReceived;

        internal void NotifyMatchActionResult(MatchActionCallback callback, OperationResult actionResult)
        {
            if (_channel.IsCurrentCallback(callback))
            {
                actionResult = ServerConnectionManager.NormalizeOperationResult(actionResult);
                if (!actionResult.IsSuccess)
                {
                    PublishError(actionResult.ErrorKey);
                }
            }
        }

        internal void NotifyFugitiveKittenResult(MatchCallback callback, OperationResult result, bool isCatch)
        {
            if (_channel.IsCurrentCallback(callback))
            {
                result = ServerConnectionManager.NormalizeOperationResult(result);
                ServerEventArgs<OperationResult> eventArgs = new ServerEventArgs<OperationResult>(result);
                if (isCatch)
                {
                    FugitiveKittenCatchResultReceived?.Invoke(_connection, eventArgs);
                }
                else
                {
                    FugitiveKittenDeadlineResultReceived?.Invoke(_connection, eventArgs);
                }
                NotifyMatchActionResult(callback, result);
            }
        }

        internal void PublishError(string errorKey)
        {
            MatchErrorReceived?.Invoke(_connection, new ServerEventArgs<string>(errorKey));
        }
    }
}