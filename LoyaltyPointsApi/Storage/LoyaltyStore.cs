using System;
using System.Collections.Generic;
using LoyaltyPointsApi.Models;

namespace LoyaltyPointsApi.Storage
{
    public enum AwardOutcome
    {
        Created,
        Duplicate,
        Conflict,
        WalletNotFound
    }

    public class AwardResult
    {
        public AwardOutcome Outcome { get; }
        public AwardRecord? Award { get; }

        private AwardResult(AwardOutcome outcome, AwardRecord? award)
        {
            Outcome = outcome;
            Award = award;
        }

        public static AwardResult Created(AwardRecord award)
        {
            return new AwardResult(AwardOutcome.Created, award);
        }

        public static AwardResult Duplicate(AwardRecord award)
        {
            return new AwardResult(AwardOutcome.Duplicate, award);
        }

        public static AwardResult Conflict()
        {
            return new AwardResult(AwardOutcome.Conflict, null);
        }

        public static AwardResult WalletNotFound()
        {
            return new AwardResult(AwardOutcome.WalletNotFound, null);
        }
    }

    public class LoyaltyStore
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, int> _wallets;
        private readonly Dictionary<(string SourceId, string ExternalTransactionId), AwardRecord> _awards;

        public LoyaltyStore()
        {
            // IDs are case-sensitive ("W100" and "w100" are different).
            _wallets = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["W100"] = 100,
                ["W200"] = 50
            };

            _awards = new Dictionary<(string SourceId, string ExternalTransactionId), AwardRecord>();
        }

        public AwardResult AddAward(
            string sourceId,
            string externalTransactionId,
            string walletId,
            int points)
        {
            var identity = (sourceId, externalTransactionId);

            // Run the check and balance update inside one lock so concurrent requests cannot slip in between.
            lock (_gate)
            {
                // Check wallet first (404 before 409) so a bad walletId doesn't consume the transaction ID.
                if (!_wallets.TryGetValue(walletId, out int currentBalance))
                {
                    return AwardResult.WalletNotFound();
                }

                if (_awards.TryGetValue(identity, out AwardRecord? existing))
                {
                    bool isSameRequest =
                        string.Equals(existing.WalletId, walletId, StringComparison.Ordinal) &&
                        existing.Points == points;

                    return isSameRequest
                        ? AwardResult.Duplicate(existing)
                        : AwardResult.Conflict();
                }

                var created = new AwardRecord(
                    Guid.NewGuid().ToString(),
                    sourceId,
                    externalTransactionId,
                    walletId,
                    points);

                _awards.Add(identity, created);
                _wallets[walletId] = currentBalance + points;

                return AwardResult.Created(created);
            }
        }

        public WalletBalanceResponse? GetWallet(string walletId)
        {
            // Use the same lock for reads so GET always sees the latest completed balance.
            lock (_gate)
            {
                if (!_wallets.TryGetValue(walletId, out int balance))
                {
                    return null;
                }

                return new WalletBalanceResponse(walletId, balance);
            }
        }
    }
}
