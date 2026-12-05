using System;
using System.ServiceModel;
using System.Windows.Threading;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class RecoveryContextConnection
    {
        internal const string RecoveryConnectionErrorKey = "Login_NetworkError";
        private const string RecoveryUnexpectedErrorKey = "Login_DataModelError";
        private const string RecoveryRequestDescription = "consultar el contexto recuperable";

        private static readonly ILog _log = LogManager.GetLogger(typeof(RecoveryContextConnection));
        private readonly IRegisteredSessionContext _session;
        private readonly Dispatcher _interfaceDispatcher;

        internal RecoveryContextConnection(IRegisteredSessionContext session, Dispatcher interfaceDispatcher)
        {
            _session = session;
            _interfaceDispatcher = interfaceDispatcher;
        }

        internal SessionRecovery GetRecoveryContext()
        {
            UsersManagerClient usersClient = null;
            string sessionToken = _session.SessionToken;

            SessionRecovery OpenAndRequest()
            {
                usersClient = new UsersManagerClient();
                ConnectionTimeouts.Open(usersClient);
                SessionRecovery openedContext = RequestContext(usersClient, sessionToken);

                return openedContext;
            }

            void ReleaseClient()
            {
                usersClient?.Abort();
            }

            SessionRecovery context = RunAndRelease(OpenAndRequest, ReleaseClient);

            return context;
        }

        internal void BeginGetRecoveryContext(string sessionToken, Func<bool> isRequestCurrent,
            Action<SessionRecovery> onCompleted)
        {
            UsersManagerClient usersClient = null;
            ICommunicationObject communication = null;

            void CompleteOnInterface(IAsyncResult openResult)
            {
                SessionRecovery EndOpenAndRequest()
                {
                    communication.EndOpen(openResult);
                    SessionRecovery openedContext = RequestContext(usersClient, sessionToken);

                    return openedContext;
                }

                if (isRequestCurrent())
                {
                    onCompleted(RunAndRelease(EndOpenAndRequest, communication.Abort));
                }
                else
                {
                    ReleaseObsoleteOpening(communication, openResult);
                }
            }

            void OnOpenCompleted(IAsyncResult openResult)
            {
                _interfaceDispatcher.BeginInvoke(new Action<IAsyncResult>(CompleteOnInterface), openResult);
            }

            void BeginOpen()
            {
                usersClient = new UsersManagerClient();
                communication = usersClient;
                ConnectionTimeouts.BeginOpen(communication, OnOpenCompleted);
            }

            if (!TryRun(BeginOpen, out SessionRecovery startFailure))
            {
                if (usersClient != null)
                {
                    TryRun(usersClient.Abort, out _);
                }
                void CompleteStartFailure()
                {
                    if (isRequestCurrent())
                    {
                        onCompleted(Normalize(startFailure));
                    }
                }

                _interfaceDispatcher.BeginInvoke(new Action(CompleteStartFailure));
            }
        }

        private static void ReleaseObsoleteOpening(ICommunicationObject client, IAsyncResult openResult)
        {
            void EndObsoleteOpening()
            {
                client.EndOpen(openResult);
            }

            try
            {
                TryRun(EndObsoleteOpening, out _);
            }
            finally
            {
                TryRun(client.Abort, out _);
            }

            _log.Info("Se descartó una apertura de recuperación obsoleta sin enviar la consulta; se liberó el canal.");
        }

        private static SessionRecovery RequestContext(UsersManagerClient usersClient, string sessionToken)
        {
            SessionRecovery context = null;

            void RequestRecoveryContext()
            {
                context = usersClient.GetRecoveryContext(sessionToken);
            }

            ConnectionTimeouts.Send(usersClient.InnerChannel, RequestRecoveryContext);

            return context;
        }

        private static SessionRecovery RunAndRelease(Func<SessionRecovery> request, Action release)
        {
            SessionRecovery context = null;

            void RunRequest()
            {
                context = request();
            }

            try
            {
                if (!TryRun(RunRequest, out SessionRecovery failure))
                {
                    context = failure;
                }
            }
            finally
            {
                TryRun(release, out _);
            }

            context = Normalize(context);

            return context;
        }

        private static SessionRecovery Normalize(SessionRecovery context)
        {
            SessionRecovery normalizedContext = OperationResultNormalizer.Normalize(context,
                RecoveryUnexpectedErrorKey, RecoveryRequestDescription);

            return normalizedContext;
        }

        private static bool TryRun(Action operation, out SessionRecovery failure)
        {
            bool wasCompleted = false;
            failure = null;

            try
            {
                operation();
                wasCompleted = true;
            }
            catch (FaultException<SystemFault> systemFault)
            {
                _log.Error(string.Format(
                    "El servidor reportó un error de infraestructura al consultar el contexto recuperable: {0}",
                    systemFault.Detail?.SystemErrorMessage), systemFault);
                failure = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryUnexpectedErrorKey);
            }
            catch (FaultException faultException)
            {
                _log.Error("El servidor devolvió una falla inesperada al consultar el contexto recuperable.",
                    faultException);
                failure = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryUnexpectedErrorKey);
            }
            catch (CommunicationException communicationException)
            {
                _log.Error("Error de comunicación al consultar el contexto recuperable.", communicationException);
                failure = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryConnectionErrorKey);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error("Se agotó el tiempo al consultar el contexto recuperable.", timeoutException);
                failure = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryConnectionErrorKey);
            }

            return wasCompleted;
        }
    }
}