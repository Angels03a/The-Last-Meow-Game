using System.Runtime.Serialization;

namespace TLMG.Contracts.DataContracts
{
    /// <summary>
    /// WCF fault contract used exclusively for catastrophic infrastructure 
    /// errors or network disconnections, never for business rules.
    /// </summary>
    [DataContract]
    public class SystemFault
    {
        /// <summary>Resource key or description of the infrastructure failure.</summary>
        [DataMember]
        public string SystemErrorMessage { get; set; }
    }
}