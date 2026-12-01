using System.ComponentModel.DataAnnotations;

namespace LoyaltyPointsApi.Models
{
    public class CreateAwardRequest
    {
        private const string IdPattern = "^[A-Za-z0-9_-]{1,64}$";

        [Required(ErrorMessage = "sourceId is required.")]
        [RegularExpression(
            IdPattern,
            ErrorMessage = "sourceId must be 1 to 64 characters and contain only letters, digits, underscores, or hyphens.")]
        public string? SourceId { get; set; }

        [Required(ErrorMessage = "externalTransactionId is required.")]
        [RegularExpression(
            IdPattern,
            ErrorMessage = "externalTransactionId must be 1 to 64 characters and contain only letters, digits, underscores, or hyphens.")]
        public string? ExternalTransactionId { get; set; }

        [Required(ErrorMessage = "walletId is required.")]
        [RegularExpression(
            IdPattern,
            ErrorMessage = "walletId must be 1 to 64 characters and contain only letters, digits, underscores, or hyphens.")]
        public string? WalletId { get; set; }

        [Required(ErrorMessage = "points is required.")]
        [Range(1, 1000, ErrorMessage = "points must be an integer between 1 and 1000.")]
        public int? Points { get; set; }
    }
}
