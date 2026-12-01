namespace LoyaltyPointsApi.Models
{
    public class WalletBalanceResponse
    {
        public string WalletId { get; }
        public int Balance { get; }

        public WalletBalanceResponse(string walletId, int balance)
        {
            WalletId = walletId;
            Balance = balance;
        }
    }
}
