using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>Confirms session revocation or supplies an error key.</summary>
    [DataContract]
    public class SessionTermination : OperationResult
    {
    }
}
