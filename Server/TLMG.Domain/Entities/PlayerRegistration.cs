namespace TLMG.Domain.Entities
{
    public class PlayerRegistration
    {
        public string Nickname { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public bool HasAcceptedTerms { get; set; }
    }
}