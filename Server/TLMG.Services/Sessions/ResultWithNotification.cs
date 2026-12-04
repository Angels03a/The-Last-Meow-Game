using System;
using System.Collections.Generic;

namespace TLMG.Services.Sessions
{
    public sealed class ResultWithNotification<TypeOfResult>
    {
        private static readonly IReadOnlyList<Action> _noNotifications = new List<Action>().AsReadOnly();

        public ResultWithNotification(TypeOfResult operationResult)
            : this(operationResult, _noNotifications)
        {
        }

        public ResultWithNotification(TypeOfResult operationResult, IReadOnlyList<Action> notifications)
        {
            OperationResult = operationResult;
            Notifications = notifications;
        }

        public TypeOfResult OperationResult { get; }

        public IReadOnlyList<Action> Notifications { get; }
    }
}