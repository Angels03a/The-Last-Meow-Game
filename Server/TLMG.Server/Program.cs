using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Linq;
using System.ServiceModel;

using log4net;
using log4net.Config;

using TLMG.DataAccess.DatabaseModel;
using TLMG.Services;

namespace TLMG.Server
{
    public class Program
    {
        private const string LogConfigFileName = "log4net.config";
        private const string ServerRunIdProperty = "ServerRunId";

        private static readonly ILog _log = LogManager.GetLogger(typeof(Program));

        public static void Main(string[] args)
        {
            string serverRunId = Guid.NewGuid().ToString("N");

            GlobalContext.Properties[ServerRunIdProperty] = serverRunId;

            ConfigureLogging();

            _log.InfoFormat("Inicio de una nueva ejecución del servidor. " +
                "Identificador de ejecución: {0}. " +
                "Las sesiones de ejecuciones anteriores no son recuperables.", serverRunId);

            if (TryPrepareDataAccess())
            {
                Bootstrapper.Initialize();
                RunHost();
            }
        }

        private static bool TryPrepareDataAccess()
        {
            bool isDataAccessConfigured = false;

            try
            {
                WarmUpEntityFramework();
                isDataAccessConfigured = true;
            }
            catch (TypeInitializationException initializationException)
            {
                _log.Fatal("Falló la inicialización de un tipo al preparar Entity Framework; la causa está en la "
                    + "excepción interna. El servidor no se iniciará.", initializationException);
            }
            catch (ConfigurationErrorsException configurationException)
            {
                _log.Fatal("No se pudo leer una sección de configuración requerida por Entity Framework o su "
                    + "proveedor; la causa está en la excepción. El servidor no se iniciará.", configurationException);
            }
            catch (ArgumentException argumentException)
            {
                _log.Fatal("Un valor de la configuración de conexión de Entity Framework es inválido; la causa está "
                    + "en la excepción. El servidor no se iniciará.", argumentException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Fatal("Entity Framework no pudo resolver la conexión TLMG_DBEntities o su proveedor; la causa "
                    + "está en la excepción. El servidor no se iniciará.", invalidOperationException);
            }

            return isDataAccessConfigured;
        }

        private static void RunHost()
        {
            ServiceHost host = null;

            try
            {
                host = new ServiceHost(typeof(ServiceImplementation));
                host.Open();

                foreach (System.ServiceModel.Description.ServiceEndpoint endpoint in host.Description.Endpoints)
                {
                    _log.InfoFormat("Punto de conexión WCF UTC={0:O} contrato={1} receiveTimeout={2} sendTimeout={3}",
                        DateTime.UtcNow, endpoint.Contract.Name, endpoint.Binding.ReceiveTimeout,
                        endpoint.Binding.SendTimeout);
                }

                _log.Info("El servidor está en ejecución. Presiona Enter para detenerlo.");
                Console.ReadLine();
                _log.Info("Se solicitó la detención del servidor desde la consola. " +
                    "Se iniciará el cierre de los servicios WCF.");
            }
            catch (AddressAlreadyInUseException addressInUseException)
            {
                _log.Fatal("El puerto del servidor ya está en uso.", addressInUseException);
            }
            catch (ConfigurationErrorsException configurationException)
            {
                _log.Fatal("La sección WCF de App.config es inválida; el servidor no se iniciará.",
                    configurationException);
            }
            catch (InvalidOperationException invalidOperationException)
            {
                _log.Fatal("La configuración del servicio WCF o de su certificado es inválida; "
                    + "el servidor no se iniciará.", invalidOperationException);
            }
            catch (CommunicationException communicationException)
            {
                _log.Fatal("No se pudo abrir el servidor.", communicationException);
            }
            catch (TimeoutException timeoutException)
            {
                _log.Fatal("Se agotó el tiempo al abrir el servidor.", timeoutException);
            }
            finally
            {
                _log.Info("Finalizando la ejecución del servidor.");
                CloseHost(host);
                _log.Info("Terminó el procedimiento de cierre del servidor.");
            }
        }

        private static void WarmUpEntityFramework()
        {
            try
            {
                using (TLMG_DBEntities database = new TLMG_DBEntities())
                {
                    database.User.Any();
                }
            }
            catch (SqlException sqlException)
            {
                _log.Error("SQL Server no pudo preparar Entity Framework; el servidor continuará el arranque.",
                    sqlException);
            }
            catch (DataException dataException)
            {
                _log.Error("No se pudo preparar Entity Framework; el servidor continuará el arranque.", dataException);
            }
        }

        private static void ConfigureLogging()
        {
            string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, LogConfigFileName);

            XmlConfigurator.Configure(new FileInfo(configPath));
        }

        private static void CloseHost(ServiceHost host)
        {
            if (host != null)
            {
                try
                {
                    if (host.State == CommunicationState.Faulted)
                    {
                        host.Abort();
                    }
                    else
                    {
                        host.Close();
                    }
                }
                catch (CommunicationException communicationException)
                {
                    _log.Warn("El servidor no se cerró limpiamente.", communicationException);
                    host.Abort();
                }
                catch (TimeoutException timeoutException)
                {
                    _log.Warn("Se agotó el tiempo al cerrar el servidor.", timeoutException);
                    host.Abort();
                }
            }
        }
    }
}