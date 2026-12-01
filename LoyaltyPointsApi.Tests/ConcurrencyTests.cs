using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LoyaltyPointsApi.Tests
{
    public class ConcurrencyTests : IDisposable
    {
        private readonly WebApplicationFactory<Program> _factory;
        private readonly HttpClient _client;

        public ConcurrencyTests()
        {
            _factory = new WebApplicationFactory<Program>();
            _client = _factory.CreateClient();
        }

        public void Dispose()
        {
            _client.Dispose();
            _factory.Dispose();
        }

        [Fact]
        public async Task ConcurrentIdenticalRequests_ReturnsOne201AndRest200()
        {
            const int requestCount = 20;
            var request = new
            {
                sourceId = "POS_CONCURRENT",
                externalTransactionId = "T-SAME",
                walletId = "W100",
                points = 25
            };

            Task<HttpResponseMessage>[] tasks = Enumerable.Range(0, requestCount)
                .Select(_ => _client.PostAsJsonAsync("/awards", request))
                .ToArray();

            HttpResponseMessage[] responses = await Task.WhenAll(tasks);

            int createdCount = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
            int okCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);

            Assert.Equal(1, createdCount);
            Assert.Equal(requestCount - 1, okCount);

            var awards = new List<AwardDto>();
            foreach (HttpResponseMessage response in responses)
            {
                AwardDto? award = await response.Content.ReadFromJsonAsync<AwardDto>();
                Assert.NotNull(award);
                awards.Add(award);
            }

            string expectedAwardId = awards[0].AwardId;
            Assert.All(awards, a => Assert.Equal(expectedAwardId, a.AwardId));

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.NotNull(wallet);
            Assert.Equal(125, wallet.Balance);
        }

        [Fact]
        public async Task ConcurrentDistinctAwards_AddsAllPointsToBalance()
        {
            const int requestCount = 20;

            Task<HttpResponseMessage>[] tasks = Enumerable.Range(1, requestCount)
                .Select(i => _client.PostAsJsonAsync("/awards", new
                {
                    sourceId = "POS_CONCURRENT",
                    externalTransactionId = $"T-DISTINCT-{i}",
                    walletId = "W100",
                    points = i
                }))
                .ToArray();

            HttpResponseMessage[] responses = await Task.WhenAll(tasks);

            Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));

            var awardIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (HttpResponseMessage response in responses)
            {
                AwardDto? award = await response.Content.ReadFromJsonAsync<AwardDto>();
                Assert.NotNull(award);
                awardIds.Add(award.AwardId);
            }

            Assert.Equal(requestCount, awardIds.Count);

            int expectedSum = Enumerable.Range(1, requestCount).Sum();
            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.NotNull(wallet);
            Assert.Equal(100 + expectedSum, wallet.Balance);
        }

        [Fact]
        public async Task ConcurrentSameIdentityDifferentPoints_ReturnsOne201AndOne409()
        {
            Task<HttpResponseMessage> request25 = _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_CONCURRENT",
                externalTransactionId = "T-RACE-POINTS",
                walletId = "W100",
                points = 25
            });

            Task<HttpResponseMessage> request30 = _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_CONCURRENT",
                externalTransactionId = "T-RACE-POINTS",
                walletId = "W100",
                points = 30
            });

            HttpResponseMessage[] responses = await Task.WhenAll(request25, request30);

            HttpResponseMessage? created = responses.SingleOrDefault(r => r.StatusCode == HttpStatusCode.Created);
            HttpResponseMessage? conflict = responses.SingleOrDefault(r => r.StatusCode == HttpStatusCode.Conflict);

            Assert.NotNull(created);
            Assert.NotNull(conflict);

            AwardDto? winningAward = await created.Content.ReadFromJsonAsync<AwardDto>();
            Assert.NotNull(winningAward);
            Assert.Contains(winningAward.Points, new[] { 25, 30 });

            WalletDto? wallet = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            Assert.NotNull(wallet);
            Assert.Equal(100 + winningAward.Points, wallet.Balance);
        }

        [Fact]
        public async Task ConcurrentSameIdentityDifferentWallets_ReturnsOne201AndOne409()
        {
            Task<HttpResponseMessage> requestW100 = _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_CONCURRENT",
                externalTransactionId = "T-RACE-WALLET",
                walletId = "W100",
                points = 25
            });

            Task<HttpResponseMessage> requestW200 = _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_CONCURRENT",
                externalTransactionId = "T-RACE-WALLET",
                walletId = "W200",
                points = 25
            });

            HttpResponseMessage[] responses = await Task.WhenAll(requestW100, requestW200);

            HttpResponseMessage? created = responses.SingleOrDefault(r => r.StatusCode == HttpStatusCode.Created);
            HttpResponseMessage? conflict = responses.SingleOrDefault(r => r.StatusCode == HttpStatusCode.Conflict);

            Assert.NotNull(created);
            Assert.NotNull(conflict);

            AwardDto? winningAward = await created.Content.ReadFromJsonAsync<AwardDto>();
            Assert.NotNull(winningAward);

            WalletDto? w100 = await _client.GetFromJsonAsync<WalletDto>("/wallets/W100");
            WalletDto? w200 = await _client.GetFromJsonAsync<WalletDto>("/wallets/W200");
            Assert.NotNull(w100);
            Assert.NotNull(w200);

            if (winningAward.WalletId == "W100")
            {
                Assert.Equal(125, w100.Balance);
                Assert.Equal(50, w200.Balance);
            }
            else
            {
                Assert.Equal("W200", winningAward.WalletId);
                Assert.Equal(100, w100.Balance);
                Assert.Equal(75, w200.Balance);
            }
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
