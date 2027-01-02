using System;

namespace Financial.Investment.Domain.Entities;

internal static class EntityGuard
{
    public static void EnsureNotEmptyId(Guid id, string message, string paramName)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(message, paramName);
        }
    }
}
