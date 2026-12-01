using System;
using LoyaltyPointsApi.Models;
using LoyaltyPointsApi.Storage;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace LoyaltyPointsApi.Controllers
{
    [ApiController]
    [Route("awards")]
    public class AwardsController : ControllerBase
    {
        private readonly LoyaltyStore _store;

        public AwardsController(LoyaltyStore store)
        {
            _store = store;
        }

        [HttpPost]
        public IActionResult CreateAward([FromBody] CreateAwardRequest request)
        {
            AwardResult result = _store.AddAward(
                request.SourceId!,
                request.ExternalTransactionId!,
                request.WalletId!,
                request.Points!.Value);

            switch (result.Outcome)
            {
                case AwardOutcome.WalletNotFound:
                    return Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Wallet not found",
                        detail: $"Wallet '{request.WalletId}' was not found.");

                case AwardOutcome.Conflict:
                    return Problem(
                        statusCode: StatusCodes.Status409Conflict,
                        title: "Award conflict",
                        detail: $"An award for source '{request.SourceId}' and externalTransactionId '{request.ExternalTransactionId}' already exists with different parameters.");

                case AwardOutcome.Duplicate:
                    return Ok(result.Award);

                case AwardOutcome.Created:
                    return StatusCode(StatusCodes.Status201Created, result.Award);

                default:
                    throw new InvalidOperationException($"Unexpected award outcome: {result.Outcome}.");
            }
        }
    }
}
