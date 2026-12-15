namespace Financial.CashFlow.Domain.Enums;

public enum AccountAction
{
    AddExpense,
    AddCharge,
    AddRefund,
    RecordCardPayment,
    RefundCreditToBank,
    AddIncome,
    AddInterest,
    TransferTo,
    TransferFrom,
    PayRecurringBill,
    PayCardStatement,
    ReceiveCardCredit,
    Reconcile,
    Deposit,
    Withdraw,
    ManagePots,
    WithdrawFromPots,
    AddEntry,
    Settle,
    PayIn,
    PayOut
}
