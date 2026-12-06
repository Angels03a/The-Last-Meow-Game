using System;
using System.Configuration;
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
                ChannelCloser.Abort(usersClient);
            }

            SessionRecovery context;
            if (string.IsNullOrWhiteSpace(sessionToken))
            {
                context = OperationResultNormalizer.CreateFailure<SessionRecovery>(SessionState.InvalidSessionErrorKey);
            }
            else
            {
                context = RunAndRelease(OpenAndRequest, ReleaseClient);
            }

            return context;
        }

        internal bool BeginGetRecoveryContext(string sessionToken, Func<bool> isRequestCurrent,
            Action<SessionRecovery> onCompleted)
        {
            bool wasAccepted = isRequestCurrent != null && onCompleted != null && isRequestCurrent();

            if (wasAccepted)
            {
                BeginRequest(sessionToken, isRequestCurrent, onCompleted);
            }

            return wasAccepted;
        }

        private void BeginRequest(string sessionToken, Func<bool> isRequestCurrent,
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
                    void AbortCommunication()
                    {
                        ChannelCloser.Abort(communication);
                    }

                    SessionRecovery context = RunAndRelease(EndOpenAndRequest, AbortCommunication);
                    if (isRequestCurrent())
                    {
                        onCompleted(context);
                    }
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

            void PostFailure(SessionRecovery failure)
            {
                void CompleteStartFailure()
                {
                    if (isRequestCurrent())
                    {
                        onCompleted(failure);
                    }
                }

                _interfaceDispatcher.BeginInvoke(new Action(CompleteStartFailure));
            }

            if (string.IsNullOrWhiteSpace(sessionToken))
            {
                PostFailure(OperationResultNormalizer.CreateFailure<SessionRecovery>(
                    SessionState.InvalidSessionErrorKey));
            }
            else if (!TryRun(BeginOpen, out SessionRecovery startFailure))
            {
                ChannelCloser.Abort(communication);
                PostFailure(Normalize(startFailure));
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
                ChannelCloser.Abort(client);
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

            if (!ConnectionTimeouts.Send(usersClient.InnerChannel, RequestRecoveryContext))
            {
                context = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryConnectionErrorKey);
            }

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
                release();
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
                _log.Error("El servidor reportó un error de infraestructura al consultar el contexto.", systemFault);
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
            catch (ObjectDisposedException disposedException)
            {
                _log.Error("El canal de recuperación fue liberado.", disposedException);
                failure = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryConnectionErrorKey);
            }
            catch (ConfigurationErrorsException configurationException)
            {
                _log.Error("La configuración del canal de recuperación no es válida.", configurationException);
                failure = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryUnexpectedErrorKey);
            }
            catch (InvalidOperationException lifecycleException)
            {
                _log.Error("El cliente de recuperación no pudo ejecutar la operación WCF.", lifecycleException);
                failure = OperationResultNormalizer.CreateFailure<SessionRecovery>(RecoveryUnexpectedErrorKey);
            }

            return wasCompleted;
        }
    }
}