using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;

namespace Financial.CashFlow.Domain.Rules;

public static class CategoryTreeOrder
{
    public static IEnumerable<Category> Of(IEnumerable<Category> categories) =>
        Below(categories.ToLookup(category => category.Parent?.Id), null);

    private static IEnumerable<Category> Below(ILookup<Guid?, Category> childrenByParentId, Guid? parentId) =>
        childrenByParentId[parentId]
            .OrderBy(category => category.Name, StringComparer.CurrentCultureIgnoreCase)
            .SelectMany(category => Below(childrenByParentId, category.Id).Prepend(category));
}
