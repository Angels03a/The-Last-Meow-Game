namespace TLMG.Client.Models
{
    public sealed class HandCardEntry
    {
        public int Index { get; set; }

        public bool IsBlind { get; set; }

        public HandCardKind Kind { get; set; }
    }
}