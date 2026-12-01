namespace LoyaltyPointsApi.Models
{
    public class AwardRecord
    {
        public string AwardId { get; }
        public string SourceId { get; }
        public string ExternalTransactionId { get; }
        public string WalletId { get; }
        public int Points { get; }

        public AwardRecord(
            string awardId,
            string sourceId,
            string externalTransactionId,
            string walletId,
            int points)
        {
            AwardId = awardId;
            SourceId = sourceId;
            ExternalTransactionId = externalTransactionId;
            WalletId = walletId;
            Points = points;
        }
    }
}
