using LoyaltyPointsApi.Models;
using LoyaltyPointsApi.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyPointsApi.Controllers
{
    [ApiController]
    [Route("wallets")]
    public class WalletsController : ControllerBase
    {
        private readonly LoyaltyStore _store;

        public WalletsController(LoyaltyStore store)
        {
            _store = store;
        }

        [HttpGet("{walletId}")]
        public IActionResult GetWallet(string walletId)
        {
            WalletBalanceResponse? wallet = _store.GetWallet(walletId);
            if (wallet == null)
            {
                return Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Wallet not found",
                    detail: $"Wallet '{walletId}' was not found.");
            }

            return Ok(wallet);
        }
    }
}
