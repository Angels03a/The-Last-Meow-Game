using System;
using System.Collections.Generic;
using System.Reflection;
using System.ServiceModel;

using Xunit;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;

using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using TLMG.Domain.Constants;
using TLMG.Services.Sessions;

namespace TLMG.Services.Tests
{
    public class ContractFaultTests : IDisposable
    {
        private static readonly FieldInfo _registryField = typeof(ServiceImplementation)
            .GetField("_sessionRegistry", BindingFlags.Static | BindingFlags.NonPublic);

        private readonly object _originalRegistry = _registryField.GetValue(null);
        private readonly ServiceImplementation _service = new ServiceImplementation();
        private readonly MemoryAppender _events = new MemoryAppender();
        private readonly Logger _logger = (Logger)LogManager.GetLogger(typeof(ServiceImplementation).Assembly,
            typeof(ServiceImplementation)).Logger;
        private readonly bool _wasConfigured;
        private readonly Level _originalLevel;

        public ContractFaultTests()
        {
            _wasConfigured = _logger.Repository.Configured;
            _originalLevel = _logger.Level;
            _logger.AddAppender(_events);
            _logger.Level = Level.Warn;
            _logger.Repository.Configured = true;
        }

        public void Dispose()
        {
            _registryField.SetValue(null, _originalRegistry);
            _logger.RemoveAppender(_events);
            _logger.Level = _originalLevel;
            _logger.Repository.Configured = _wasConfigured;
            _events.Close();
        }

        [Fact]
        public void CheckSession_WhenDeadlineEvaluationRunsOutOfMemory_LogsOnceAndReturnsDeclaredFault()
        {
            int attempts = 0;
            OutOfMemoryException failure = new OutOfMemoryException();
            _registryField.SetValue(null, new SessionRegistry(ReadClock));

            FaultException<SystemFault> fault =
                Assert.Throws<FaultException<SystemFault>>(() => _service.CheckSession(string.Empty));

            Assert.Equal(1, attempts);
            Assert.Equal(ErrorKeys.Common.OutOfMemory, fault.Detail.SystemErrorMessage);
            Assert.Equal("Memoria insuficiente en el servidor.", fault.Reason.ToString());
            LoggingEvent logged = Assert.Single(_events.GetEvents());
            Assert.Equal(Level.Fatal, logged.Level);
            Assert.Equal("Memoria insuficiente al comprobar la sesión.", logged.RenderedMessage);
            Assert.Same(failure, logged.ExceptionObject);

            DateTime ReadClock()
            {
                attempts++;
                throw failure;
            }
        }

        [Fact]
        public void CheckSession_WhenDeadlineEvaluationFails_PropagatesTheOriginalExceptionOnce()
        {
            int attempts = 0;
            InvalidOperationException failure = new InvalidOperationException();
            _registryField.SetValue(null, new SessionRegistry(ReadClock));

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => _service.CheckSession(string.Empty)));
            Assert.Equal(1, attempts);
            Assert.Empty(_events.GetEvents());

            DateTime ReadClock()
            {
                attempts++;
                throw failure;
            }
        }

        [Theory]
        [InlineData(typeof(CommunicationException))]
        [InlineData(typeof(TimeoutException))]
        [InlineData(typeof(ObjectDisposedException))]
        public void LogOut_WhenFirstCallbackFails_PreservesTerminationAndDeliversRemainingPresence(Type failureType)
        {
            FriendsScenario scenario = new FriendsScenario();
            _registryField.SetValue(null, scenario.Registry);
            Exception failure = (Exception)Activator.CreateInstance(failureType, "canal de prueba");
            scenario.AlphaCallback.PresenceFailure = failure;
            int[] friends = { FriendsScenario.AlphaUserId, FriendsScenario.BravoUserId };
            scenario.Registry.SubscribeFriendsChannel(new SessionChannelCaller(scenario.CharlieToken, "charlie"),
                new FriendsCallbackStub(), friends);

            SessionTermination result = _service.LogOut(scenario.CharlieToken);

            Assert.True(result.IsSuccess);
            Assert.Equal(string.Empty, result.ErrorKey);
            Assert.False(scenario.Registry.TryFindSessionByToken(scenario.CharlieToken, out _));
            Assert.Single(scenario.AlphaCallback.PresenceChanges);
            Friend presence = Assert.Single(scenario.BravoCallback.PresenceChanges);
            Assert.Equal(FriendsScenario.CharlieUserId, presence.UserId);
            Assert.False(presence.IsOnline);
            LoggingEvent logged = Assert.Single(_events.GetEvents());
            Assert.Equal(Level.Warn, logged.Level);
            Assert.Same(failure, logged.ExceptionObject);
        }

        [Fact]
        public void RequestReplyOperations_DeclareSystemFault()
        {
            Type[] contracts = { typeof(IUsersManager), typeof(IPasswordManager), typeof(ISessionManager) };
            List<string> violations = new List<string>();

            foreach (Type contract in contracts)
            {
                bool hasInspectedOperation = false;
                foreach (MethodInfo method in contract.GetMethods())
                {
                    OperationContractAttribute operation = method.GetCustomAttribute<OperationContractAttribute>();
                    if (operation != null && !operation.IsOneWay)
                    {
                        hasInspectedOperation = true;
                        bool hasSystemFaultContract = false;
                        foreach (FaultContractAttribute fault in method.GetCustomAttributes<FaultContractAttribute>())
                        {
                            hasSystemFaultContract |= fault.DetailType == typeof(SystemFault);
                        }
                        if (!hasSystemFaultContract)
                        {
                            violations.Add(contract.Name + "." + method.Name + " lacks SystemFault.");
                        }
                    }
                }
                if (!hasInspectedOperation)
                {
                    violations.Add(contract.Name + " has no request-reply operations.");
                }
            }

            Assert.Empty(violations);
        }
    }
}
