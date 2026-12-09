using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class MensaisService : IMensaisService
{
    private const string EntityType = "RecurringBill";

    private readonly ICashFlowRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<MensaisService> _logger;

    public MensaisService(ICashFlowRepository repository, ITelemetryTracer tracer, ILogger<MensaisService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<RecurringBillDTO> CreateBillAsync(RecurringBillCreateDTO request)
    {
        using var span = StartSpan("CreateBill");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            if (!AreaParser.TryParse(request.Area, out var area))
            {
                throw new ArgumentException($"Area '{request.Area}' is not recognized.");
            }

            // NitNumber/MinimumWageValue are INSS-specific and only ever populated by the
            // spreadsheet import (which builds RecurringBill directly); bills added here start without them.
            var bill = RecurringBill.Create(
                request.DueDay, request.Description, request.Value, area, request.Note, nitNumber: null, minimumWageValue: null);

            await _repository.ApplyAndSaveAsync(() =>
            {
                _repository.AddRecurringBill(bill);
                return true;
            }).ConfigureAwait(false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, bill.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "CreateBill");
            return ToDto(bill);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteBillAsync(Guid id)
    {
        using var span = StartSpan("DeleteBill");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            _ = _repository.GetRecurringBills().FirstOrThrow(b => b.Id == id, "Recurring bill", id);

            await _repository.ApplyAndSaveAsync(() =>
            {
                _repository.DeleteRecurringBill(id);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteBill");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<RecurringBillDTO> GetBills()
    {
        using var span = StartSpan("GetBills");
        try
        {
            var result = InListingOrder(_repository.GetRecurringBills());

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetBills");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<RecurringBillDTO> UpdateBillAsync(Guid id, RecurringBillUpdateDTO request)
    {
        using var span = StartSpan("UpdateBill");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var bill = _repository.GetRecurringBills().FirstOrThrow(b => b.Id == id, "Recurring bill", id);

            if (!AreaParser.TryParse(request.Area, out var area))
            {
                throw new ArgumentException($"Area '{request.Area}' is not recognized.");
            }

            if (!BillStatusParser.TryParse(request.Status, out var status))
            {
                throw new ArgumentException($"Status '{request.Status}' is not recognized.");
            }

            await _repository.ApplyAndSaveAsync(() =>
            {
                bill.Update(
                    request.DueDay, request.Description, request.Value, area, request.Note,
                    request.NitNumber, request.MinimumWageValue, status);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateBill");
            return ToDto(bill);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<RecurringBillDTO> UpdateBillStatusAsync(Guid id, RecurringBillStatusUpdateDTO request)
    {
        using var span = StartSpan("UpdateBillStatus");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var bill = _repository.GetRecurringBills().FirstOrThrow(b => b.Id == id, "Recurring bill", id);

            if (!BillStatusParser.TryParse(request.Status, out var status))
            {
                throw new ArgumentException(
                    $"Status '{request.Status}' is not recognized. Must be one of: Unset, Scheduled, Paid.");
            }

            await _repository.ApplyAndSaveAsync(() =>
            {
                bill.SetStatus(status);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateBillStatus");
            return ToDto(bill);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<RecurringBillDTO> MarkBillPaidAsync(Guid id, RecurringBillMarkPaidDTO request)
    {
        using var span = StartSpan("MarkBillPaid");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var bill = _repository.GetRecurringBills().FirstOrThrow(b => b.Id == id, "Recurring bill", id);
            var expense = request.Expense is null ? null : BuildPaymentExpense(bill, request.Expense);

            await _repository.ApplyAndSaveAsync(() =>
            {
                if (expense is not null)
                {
                    _repository.AddExpense(expense);
                    bill.RememberPaymentCategory(expense.Category.Id);
                }

                bill.SetStatus(BillStatus.Paid);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "MarkBillPaid");
            return ToDto(bill);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<IReadOnlyList<RecurringBillDTO>> ResetAllToUnsetAsync()
    {
        using var span = StartSpan("ResetAllToUnset");
        try
        {
            var bills = _repository.GetRecurringBills().ToList();
            await _repository.ApplyAndSaveAsync(() =>
            {
                foreach (var bill in bills)
                {
                    bill.ResetToUnset();
                }

                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "ResetAllToUnset");
            return InListingOrder(bills);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private Expense BuildPaymentExpense(RecurringBill bill, RecurringBillPaymentExpenseDTO request)
    {
        if (bill.Area != Area.UK)
        {
            throw new ArgumentException("Only a UK bill can record a payment expense.");
        }

        if (bill.Status == BillStatus.Paid)
        {
            throw new ArgumentException("The bill is already Paid; recording another payment expense would duplicate it.");
        }

        DescriptionValidator.EnsureWithinLimit(request.Description);

        var category = CashFlowReferenceResolver.ResolveActiveCategory(_repository.GetCategories(), request.CategoryId);
        var bank = CashFlowReferenceResolver.ResolvePaymentSource(
            _repository.GetAccounts().Where(account => account.Has(Capability.CanPayBills) || account.Has(Capability.HasStatements)), request.PaymentSourceBankId);

        return Expense.Create(request.Date, request.Description, request.Value, category, bank, creditCard: null);
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(MensaisService), operationName, EntityType);
    }

    private static List<RecurringBillDTO> InListingOrder(IEnumerable<RecurringBill> bills) =>
        bills.OrderBy(bill => bill.DueDay).ThenBy(bill => bill.Description, StringComparer.InvariantCultureIgnoreCase).Select(ToDto).ToList();

    private static RecurringBillDTO ToDto(RecurringBill bill) => new()
    {
        Id = bill.Id,
        DueDay = bill.DueDay,
        Description = bill.Description,
        Value = bill.Value,
        Area = bill.Area.ToString(),
        Note = bill.Note,
        NitNumber = bill.NitNumber,
        MinimumWageValue = bill.MinimumWageValue,
        Status = bill.Status.ToString(),
        LastPaidCategoryId = bill.LastPaidCategoryId
    };
}
