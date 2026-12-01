using Financial.Investment.Application.DTOs;

namespace Financial.Investment.Application.Interfaces;

public interface IBalanceHoldingMigrationService
{
    Task<BalanceHoldingMigrationReportDTO> MigrateAsync(BalanceHoldingMigrationRequest request);
}
