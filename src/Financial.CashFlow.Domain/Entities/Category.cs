using System;

namespace Financial.CashFlow.Domain.Entities
{
    public class Category
    {
        public const string PathSeparator = " › ";
        public const char NameSeparator = '›';

        private bool _isInvestment;
        private bool _isTithe;

        public Guid Id { get; private set; }
        public string Name { get; private set; } = string.Empty;
        public bool Active { get; private set; }

        public bool IsInvestment
        {
            get => Parent is null ? _isInvestment : TopLevel.IsInvestment;
            private set => _isInvestment = value;
        }

        public bool IsTithe
        {
            get => Parent is null ? _isTithe : TopLevel.IsTithe;
            private set => _isTithe = value;
        }

        public Category? Parent { get; private set; }

        public bool IsTopLevel => Parent is null;
        public Category TopLevel => Parent?.TopLevel ?? this;
        public bool IsEffectivelyActive => Active && (Parent?.IsEffectivelyActive ?? true);
        public string Path => Parent is null ? Name : Parent.Path + PathSeparator + Name;
        public int Depth => Parent is null ? 0 : Parent.Depth + 1;

        private Category() { }

        public static Category Create(
            string name, bool isInvestment = false, bool isTithe = false, bool isActive = true, Category? parent = null)
        {
            EnsureValidName(name);

            var category = new Category
            {
                Id = Guid.NewGuid(),
                Name = name,
                Active = isActive
            };
            category.SetParent(parent);
            category.SetOwnFlags(isInvestment, isTithe);
            return category;
        }

        /// <summary>Updates this category's fields. Callers own uniqueness checks, since only the
        /// repository can see across every category.</summary>
        public void Update(string name, bool active, bool isInvestment, bool isTithe)
        {
            EnsureValidName(name);

            Name = name;
            Active = active;
            SetOwnFlags(isInvestment, isTithe);
        }

        public bool IsSelfOrDescendantOf(Category ancestor)
        {
            for (Category? current = this; current is not null; current = current.Parent)
            {
                if (current.Id == ancestor.Id)
                {
                    return true;
                }
            }

            return false;
        }

        public void MoveTo(Category? parent)
        {
            EnsureMoveKeepsFlags(parent);
            SetParent(parent);
        }

        public void AttachStoredParent(Category parent) => SetParent(parent);

        private void SetParent(Category? parent)
        {
            if (parent is not null && parent.IsSelfOrDescendantOf(this))
            {
                throw new ArgumentException("A category can't be moved under itself or one of its sub-categories.");
            }

            Parent = parent;
            if (parent is not null)
            {
                _isInvestment = false;
                _isTithe = false;
            }
        }

        private void EnsureMoveKeepsFlags(Category? parent)
        {
            var movedInvestment = parent?.IsInvestment ?? (Parent is null && _isInvestment);
            var movedTithe = parent?.IsTithe ?? (Parent is null && _isTithe);
            if (movedInvestment == IsInvestment && movedTithe == IsTithe)
            {
                return;
            }

            var flag = movedTithe != IsTithe ? "as tithe" : "as investment";
            throw new ArgumentException(
                $"Moving {Name} {MoveDescription(parent)} would change whether its expenses count {flag}. Change the category on those expenses instead.");
        }

        private string MoveDescription(Category? parent) =>
            parent is null || (Parent is not null && (IsInvestment || IsTithe))
                ? $"out of {TopLevel.Name}"
                : $"into {parent.TopLevel.Name}";

        private void SetOwnFlags(bool isInvestment, bool isTithe)
        {
            if (Parent is not null)
            {
                return;
            }

            _isInvestment = isInvestment;
            _isTithe = isTithe;
        }

        private static void EnsureValidName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Category name is required.");
            }

            if (name.Contains(NameSeparator))
            {
                throw new ArgumentException($"A category name can't contain {NameSeparator}.");
            }
        }
    }
}
