namespace Financial.Api.Tests.Access;

internal static class ValidExpense
{
    public const string BankId = "8f3b1c1a-2e3a-4b1a-9a7f-100000000001";
    public const string Description = "Weekly groceries";

    public const string Json = $$"""
        {
          "date": "2026-07-15",
          "description": "{{Description}}",
          "value": 54.32,
          "categoryId": "8f3b1c1a-2e3a-4b1a-9a7f-600000000008",
          "paymentSourceBankId": "{{BankId}}"
        }
        """;
}
