namespace Financial.Investment.Domain.Entities;

public enum PriceSource
{
    Unknown = 0,
    Manual,
    ProviderValuation,
    Google,
    Yahoo,
    StatusInvest,
    DicionarioDoInvestidor,
    Redentia,
    TesouroTransparente,
    Cvm
}
