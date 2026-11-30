using System;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class MatchActionNotifications
    {
        private const string UnexpectedErrorKey = "Common_UnexpectedError";
        private readonly object _eventSender;
        private readonly MatchChannel _channel;

        internal MatchActionNotifications(object eventSender, MatchChannel channel)
        {
            _eventSender = eventSender;
            _channel = channel;
        }

        internal event EventHandler<ServerEventArgs<string>> MatchErrorReceived;

        internal event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenCatchResultReceived;

        internal event EventHandler<ServerEventArgs<OperationResult>> FugitiveKittenDeadlineResultReceived;

        internal void NotifyMatchActionResult(MatchActionCallback callback, OperationResult actionResult)
        {
            if (_channel.IsCurrentCallback(callback))
            {
                actionResult = OperationResultNormalizer.Normalize(actionResult, UnexpectedErrorKey);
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
                result = OperationResultNormalizer.Normalize(result, UnexpectedErrorKey);
                ServerEventArgs<OperationResult> eventArgs = new ServerEventArgs<OperationResult>(result);
                if (isCatch)
                {
                    FugitiveKittenCatchResultReceived?.Invoke(_eventSender, eventArgs);
                }
                else
                {
                    FugitiveKittenDeadlineResultReceived?.Invoke(_eventSender, eventArgs);
                }
                NotifyMatchActionResult(callback, result);
            }
        }

        internal void PublishError(string errorKey)
        {
            MatchErrorReceived?.Invoke(_eventSender, new ServerEventArgs<string>(errorKey));
        }
    }
}