using System.Text;
using Financial.Investment.BalanceHoldingMigration.CommandLine;

Console.OutputEncoding = Encoding.UTF8;
return await BalanceHoldingMigrationCommand.RunAsync(args, AppContext.BaseDirectory, Console.Out, Console.Error, TimeProvider.System);
