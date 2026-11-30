using System;
using System.ServiceModel;

using log4net;

using TLMG.Client.UsersManagerReference;

namespace TLMG.Client.Communication
{
    internal sealed class RecoveryContextConnection
    {
        private const string RecoveryConnectionErrorKey = "Login_NetworkError";
        private const string RecoveryUnexpectedErrorKey = "Login_DataModelError";

        private static readonly ILog _log = LogManager.GetLogger(typeof(RecoveryContextConnection));
        private readonly IRegisteredSessionContext _session;

        internal RecoveryContextConnection(IRegisteredSessionContext session)
        {
            _session = session;
        }

        internal OperationRecoveryContextResult GetRecoveryContext()
        {
            UsersManagerClient usersClient = null;
            OperationRecoveryContextResult context = null;

            void RequestRecoveryContext()
            {
                context = usersClient.GetRecoveryContext(_session.SessionToken);
            }

            try
            {
                usersClient = new UsersManagerClient();
                ConnectionTimeouts.Open(usersClient);
                ConnectionTimeouts.Send(usersClient.InnerChannel, RequestRecoveryContext);
            }
            catch (FaultException<SystemFault> systemFault)
            {
                _log.Error(string.Format(
                    "El servidor reportó un error de infraestructura al consultar el contexto recuperable: {0}",
                    systemFault.Detail?.SystemErrorMessage), systemFault);
                context = OperationResultNormalizer.CreateFailure<OperationRecoveryContextResult>(
                    RecoveryUnexpectedErrorKey);
            }
            catch (FaultException faultException)
            {
                _log.Error("El servidor devolvió una falla inesperada al consultar el contexto recuperable.",
                    faultException);
                context = OperationResultNormalizer.CreateFailure<OperationRecoveryContextResult>(
                    RecoveryUnexpectedErrorKey);
            }
            catch (CommunicationException communicationException)
            {
                _log.Error("Error de comunicación al consultar el contexto recuperable.", communicationException);
                context = OperationResultNormalizer.CreateFailure<OperationRecoveryContextResult>(
                    RecoveryConnectionErrorKey);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Error("Se agotó el tiempo al consultar el contexto recuperable.", timeoutException);
                context = OperationResultNormalizer.CreateFailure<OperationRecoveryContextResult>(
                    RecoveryConnectionErrorKey);
            }
            finally
            {
                usersClient?.Abort();
            }

            context = OperationResultNormalizer.Normalize(context, RecoveryUnexpectedErrorKey,
                "consultar el contexto recuperable");

            return context;
        }
    }
}