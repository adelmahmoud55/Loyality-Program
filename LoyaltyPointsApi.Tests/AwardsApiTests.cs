using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LoyaltyPointsApi.Tests
{
    public class AwardsApiTests : IDisposable
    {
        private readonly WebApplicationFactory<Program> _factory;
        private readonly HttpClient _client;

        public AwardsApiTests()
        {
            _factory = new WebApplicationFactory<Program>();
            _client = _factory.CreateClient();
        }

        public void Dispose()
        {
            _client.Dispose();
            _factory.Dispose();
        }

        [Theory]
        [InlineData("W100", 100)]
        [InlineData("W200", 50)]
        public async Task GetWallet_SeededWallets_ReturnsInitialBalance(string walletId, int expectedBalance)
        {
            HttpResponseMessage response = await _client.GetAsync($"/wallets/{walletId}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            WalletDto? body = await response.Content.ReadFromJsonAsync<WalletDto>();
            Assert.NotNull(body);
            Assert.Equal(walletId, body.WalletId);
            Assert.Equal(expectedBalance, body.Balance);
        }

        [Theory]
        [InlineData("W999")]
        [InlineData("w100")]
        public async Task GetWallet_UnknownOrWrongCase_Returns404(string walletId)
        {
            HttpResponseMessage response = await _client.GetAsync($"/wallets/{walletId}");

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

            ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal(404, problem.Status);
        }

        [Fact]
        public async Task CreateAward_ValidRequest_Returns201AndUpdatesBalance()
        {
            var request = new
            {
                sourceId = "POS_A",
                externalTransactionId = "T1",
                walletId = "W100",
                points = 25
            };

            HttpResponseMessage response = await _client.PostAsJsonAsync("/awards", request);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            AwardDto? award = await response.Content.ReadFromJsonAsync<AwardDto>();
            Assert.NotNull(award);
            Assert.False(string.IsNullOrWhiteSpace(award.AwardId));
            Assert.Equal("POS_A", award.SourceId);
            Assert.Equal("T1", award.ExternalTransactionId);
            Assert.Equal("W100", award.WalletId);
            Assert.Equal(25, award.Points);

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.NotNull(wallet);
            Assert.Equal(125, wallet.Balance);
        }

        [Fact]
        public async Task CreateAward_MinAndMaxPoints_Returns201()
        {
            HttpResponseMessage minResponse = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-MIN",
                walletId = "W100",
                points = 1
            });

            HttpResponseMessage maxResponse = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-MAX",
                walletId = "W100",
                points = 1000
            });

            Assert.Equal(HttpStatusCode.Created, minResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Created, maxResponse.StatusCode);

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.NotNull(wallet);
            Assert.Equal(1101, wallet.Balance);
        }

        [Fact]
        public async Task CreateAward_MatchingRetry_Returns200WithoutAddingPointsAgain()
        {
            var request = new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-RETRY",
                walletId = "W100",
                points = 40
            };

            HttpResponseMessage first = await _client.PostAsJsonAsync("/awards", request);
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            AwardDto? firstAward = await first.Content.ReadFromJsonAsync<AwardDto>();
            Assert.NotNull(firstAward);

            HttpResponseMessage retry = await _client.PostAsJsonAsync("/awards", request);
            Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            AwardDto? retryAward = await retry.Content.ReadFromJsonAsync<AwardDto>();
            Assert.NotNull(retryAward);

            Assert.Equal(firstAward.AwardId, retryAward.AwardId);
            Assert.Equal(firstAward.SourceId, retryAward.SourceId);
            Assert.Equal(firstAward.ExternalTransactionId, retryAward.ExternalTransactionId);
            Assert.Equal(firstAward.WalletId, retryAward.WalletId);
            Assert.Equal(firstAward.Points, retryAward.Points);

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.NotNull(wallet);
            Assert.Equal(140, wallet.Balance);
        }

        [Fact]
        public async Task CreateAward_SameIdentityDifferentPoints_Returns409()
        {
            await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-DIFF-PTS",
                walletId = "W100",
                points = 25
            });

            HttpResponseMessage conflict = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-DIFF-PTS",
                walletId = "W100",
                points = 30
            });

            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);

            ProblemDetails? problem = await conflict.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal(409, problem.Status);

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.NotNull(wallet);
            Assert.Equal(125, wallet.Balance);
        }

        [Fact]
        public async Task CreateAward_SameIdentityDifferentWallet_Returns409()
        {
            await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-DIFF-WALLET",
                walletId = "W100",
                points = 25
            });

            HttpResponseMessage conflict = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-DIFF-WALLET",
                walletId = "W200",
                points = 25
            });

            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);

            WalletDto? w100 = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            WalletDto? w200 = await _client.GetFromJsonAsync<WalletDto>("/wallets/W200");
            Assert.Equal(125, w100?.Balance);
            Assert.Equal(50, w200?.Balance);
        }

        [Fact]
        public async Task CreateAward_UnknownWallet_Returns404AndAllowsRetryWithValidWallet()
        {
            HttpResponseMessage notFound = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-REUSE",
                walletId = "W999",
                points = 20
            });

            Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
            Assert.Equal("application/problem+json", notFound.Content.Headers.ContentType?.MediaType);

            HttpResponseMessage retry = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-REUSE",
                walletId = "W200",
                points = 20
            });

            Assert.Equal(HttpStatusCode.Created, retry.StatusCode);

            WalletDto? w200 = await _client.GetFromJsonAsync<WalletDto>("/wallets/W200");
            Assert.Equal(70, w200?.Balance);
        }

        [Fact]
        public async Task CreateAward_UnknownWalletAndExistingIdentity_Returns404Before409()
        {
            HttpResponseMessage created = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-PRECEDENCE",
                walletId = "W100",
                points = 20
            });
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);

            // Both unknown wallet (404) and conflicting identity (409) apply; 404 wins.
            HttpResponseMessage response = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-PRECEDENCE",
                walletId = "W999",
                points = 99
            });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

            WalletDto? w100 = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.Equal(120, w100?.Balance);
        }

        [Fact]
        public async Task CreateAward_SameTransactionIdFromDifferentSource_CreatesSeparateAward()
        {
            HttpResponseMessage first = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-SHARED",
                walletId = "W100",
                points = 15
            });

            HttpResponseMessage second = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_B",
                externalTransactionId = "T-SHARED",
                walletId = "W100",
                points = 15
            });

            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            Assert.Equal(HttpStatusCode.Created, second.StatusCode);

            AwardDto? firstAward = await first.Content.ReadFromJsonAsync<AwardDto>();
            AwardDto? secondAward = await second.Content.ReadFromJsonAsync<AwardDto>();
            Assert.NotNull(firstAward);
            Assert.NotNull(secondAward);
            Assert.NotEqual(firstAward.AwardId, secondAward.AwardId);

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.Equal(130, wallet?.Balance);
        }

        [Fact]
        public async Task CreateAward_IdsAreCaseSensitive()
        {
            HttpResponseMessage upper = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-CASE",
                walletId = "W100",
                points = 10
            });

            HttpResponseMessage lowerSource = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "pos_a",
                externalTransactionId = "T-CASE",
                walletId = "W100",
                points = 10
            });

            HttpResponseMessage lowerWallet = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-CASE-2",
                walletId = "w100",
                points = 10
            });

            Assert.Equal(HttpStatusCode.Created, upper.StatusCode);
            Assert.Equal(HttpStatusCode.Created, lowerSource.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, lowerWallet.StatusCode);

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.Equal(120, wallet?.Balance);
        }

        private sealed class AwardDto
        {
            public string AwardId { get; set; } = string.Empty;
            public string SourceId { get; set; } = string.Empty;
            public string ExternalTransactionId { get; set; } = string.Empty;
            public string WalletId { get; set; } = string.Empty;
            public int Points { get; set; }
        }

        private sealed class WalletDto
        {
            public string WalletId { get; set; } = string.Empty;
            public int Balance { get; set; }
        }
    }
}
