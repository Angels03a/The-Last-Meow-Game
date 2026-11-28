using System;
using System.Collections.Generic;
using System.Reflection;
using System.ServiceModel;
using TLMG.Contracts;
using TLMG.Contracts.DataContracts;
using Xunit;

namespace TLMG.Services.Tests
{
    public class ContractFaultTests
    {
        [Fact]
        public void RequestReplyOperations_DeclareSystemFault()
        {
            Type[] contracts = { typeof(IUsersManager), typeof(IPasswordManager), typeof(ISessionManager) };
            List<string> violations = new List<string>();

            foreach (Type contract in contracts)
            {
                bool inspectedOperation = false;
                foreach (MethodInfo method in contract.GetMethods())
                {
                    OperationContractAttribute operation = method.GetCustomAttribute<OperationContractAttribute>();
                    if (operation != null && !operation.IsOneWay)
                    {
                        inspectedOperation = true;
                        bool declaresSystemFault = false;
                        foreach (FaultContractAttribute fault in method.GetCustomAttributes<FaultContractAttribute>())
                        {
                            declaresSystemFault |= fault.DetailType == typeof(SystemFault);
                        }
                        if (!declaresSystemFault)
                        {
                            violations.Add(contract.Name + "." + method.Name + " lacks SystemFault.");
                        }
                    }
                }
                if (!inspectedOperation)
                {
                    violations.Add(contract.Name + " has no request-reply operations.");
                }
            }

            Assert.Empty(violations);
        }
    }
}
