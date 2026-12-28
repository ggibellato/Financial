using System.Globalization;

namespace Financial.CashFlow.Application.Exceptions;

public sealed class DuplicateRecordDateException(DateOnly date) : Exception(
    $"There is already a record for {date.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}. Open it or choose another date.");
