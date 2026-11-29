using System;

namespace Financial.Investment.Domain.ValueObjects;

public sealed record WithdrawalPreview(
    decimal? BalanceOnDate,
    DateOnly? BalanceEntryDate,
    decimal? CostRemoved,
    decimal? RealisedGain,
    decimal? RealisedGainNet);
