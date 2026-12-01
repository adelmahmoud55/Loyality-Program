using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace LoyaltyPointsApi.Tests
{
    public class ValidationTests : IDisposable
    {
        private readonly WebApplicationFactory<Program> _factory;
        private readonly HttpClient _client;

        public ValidationTests()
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
        public async Task CreateAward_StringPoints_Returns400()
        {
            // Verifies JsonNumberHandling.Strict rejects quoted strings like "25".
            const string json = """{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":"25"}""";
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _client.PostAsync("/awards", content);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

            ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal(400, problem.Status);
        }

        [Theory]
        [InlineData("""{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":25.5}""")]
        [InlineData("""{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":25.0}""")]
        public async Task CreateAward_DecimalPoints_Returns400(string json)
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = await _client.PostAsync("/awards", content);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

            ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal(400, problem.Status);
        }

        [Theory]
        [InlineData("missing sourceId", """{"externalTransactionId":"T1","walletId":"W100","points":10}""")]
        [InlineData("missing externalTransactionId", """{"sourceId":"POS_A","walletId":"W100","points":10}""")]
        [InlineData("missing walletId", """{"sourceId":"POS_A","externalTransactionId":"T1","points":10}""")]
        [InlineData("missing points", """{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100"}""")]
        [InlineData("empty sourceId", """{"sourceId":"","externalTransactionId":"T1","walletId":"W100","points":10}""")]
        [InlineData("whitespace sourceId", """{"sourceId":"   ","externalTransactionId":"T1","walletId":"W100","points":10}""")]
        [InlineData("space in sourceId", """{"sourceId":"POS A","externalTransactionId":"T1","walletId":"W100","points":10}""")]
        [InlineData("invalid char in externalTransactionId", """{"sourceId":"POS_A","externalTransactionId":"T@1","walletId":"W100","points":10}""")]
        [InlineData("invalid char in walletId", """{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W/100","points":10}""")]
        [InlineData("zero points", """{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":0}""")]
        [InlineData("negative points", """{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":-5}""")]
        [InlineData("points above max", """{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":1001}""")]
        [InlineData("boolean points", """{"sourceId":"POS_A","externalTransactionId":"T1","walletId":"W100","points":true}""")]
        [InlineData("empty body", "")]
        [InlineData("malformed json", "{invalid json")]
        [InlineData("array body", "[]")]
        [InlineData("null body", "null")]
        [InlineData("string body", "\"just a string\"")]
        [InlineData("number body", "123")]
        public async Task CreateAward_InvalidFieldsOrMalformedJson_Returns400(string caseName, string rawJson)
        {
            using var content = new StringContent(rawJson, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await _client.PostAsync("/awards", content);

            Assert.True(
                response.StatusCode == HttpStatusCode.BadRequest,
                $"Case '{caseName}' expected 400 BadRequest but got {(int)response.StatusCode} {response.StatusCode}.");
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

            ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
            Assert.NotNull(problem);
            Assert.Equal(400, problem.Status);
        }

        [Fact]
        public async Task CreateAward_IdOver64Chars_Returns400_And64Chars_Returns201()
        {
            string id65 = new string('A', 65);
            string id64 = new string('A', 64);

            HttpResponseMessage tooLong = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = id65,
                externalTransactionId = "T-LEN",
                walletId = "W100",
                points = 10
            });

            HttpResponseMessage exactMax = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = id64,
                externalTransactionId = id64,
                walletId = "W100",
                points = 10
            });

            Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
            Assert.Equal(HttpStatusCode.Created, exactMax.StatusCode);
        }

        [Fact]
        public async Task CreateAward_InvalidFieldsWithUnknownWallet_Returns400Before404()
        {
            HttpResponseMessage response = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "POS_A",
                externalTransactionId = "T-PRECEDENCE",
                walletId = "W999",
                points = 0
            });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }

        [Fact]
        public async Task CreateAward_InvalidRequest_ReturnsClearErrorMessages()
        {
            HttpResponseMessage response = await _client.PostAsJsonAsync("/awards", new
            {
                sourceId = "INVALID SPACE",
                externalTransactionId = "",
                walletId = "W100",
                points = 1001
            });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            ValidationProblemDetails? problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
            Assert.NotNull(problem);
            Assert.Contains("SourceId", problem.Errors.Keys);
            Assert.Contains("ExternalTransactionId", problem.Errors.Keys);
            Assert.Contains("Points", problem.Errors.Keys);
            Assert.Contains("1 to 64 characters", problem.Errors["SourceId"][0]);
            Assert.Contains("required", problem.Errors["ExternalTransactionId"][0]);
            Assert.Contains("between 1 and 1000", problem.Errors["Points"][0]);
        }
    }
}
