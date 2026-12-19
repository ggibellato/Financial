using Financial.CashFlow.Domain.Entities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.Entities
{
    [Trait("Category", "Unit")]
    public class CategoryTests
    {
        [Fact]
        public void Create_WithValidValues_SetsAllProperties()
        {
            var category = Category.Create("Mercado", isInvestment: true, isTithe: true, isActive: false);

            using (new AssertionScope())
            {
                category.Id.Should().NotBeEmpty();
                category.Name.Should().Be("Mercado");
                category.Active.Should().BeFalse();
                category.IsInvestment.Should().BeTrue();
                category.IsTithe.Should().BeTrue();
            }
        }

        [Fact]
        public void Create_DefaultsActiveToTrueAndFlagsToFalse()
        {
            var category = Category.Create("Mercado");

            using (new AssertionScope())
            {
                category.Active.Should().BeTrue();
                category.IsInvestment.Should().BeFalse();
                category.IsTithe.Should().BeFalse();
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Create_WithoutAName_Throws(string? name)
        {
            var act = () => Category.Create(name!);

            act.Should().Throw<ArgumentException>();
        }

        [Fact]
        public void Update_ChangesAllFields()
        {
            var category = Category.Create("Mercado", isInvestment: false, isTithe: false, isActive: true);

            category.Update("Casa", active: false, isInvestment: true, isTithe: true);

            using (new AssertionScope())
            {
                category.Name.Should().Be("Casa");
                category.Active.Should().BeFalse();
                category.IsInvestment.Should().BeTrue();
                category.IsTithe.Should().BeTrue();
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Update_WithoutAName_ThrowsAndLeavesPriorValuesUntouched(string? name)
        {
            var category = Category.Create("Mercado", isInvestment: false, isTithe: false, isActive: true);

            var act = () => category.Update(name!, active: false, isInvestment: true, isTithe: true);

            using (new AssertionScope())
            {
                act.Should().Throw<ArgumentException>();
                category.Name.Should().Be("Mercado");
                category.Active.Should().BeTrue();
                category.IsInvestment.Should().BeFalse();
                category.IsTithe.Should().BeFalse();
            }
        }

        [Fact]
        public void Create_UnderFourLevels_IsAcceptedWithItsPathAndDepth()
        {
            var level1 = Category.Create("Gleison");
            var level2 = Category.Create("Clothes", parent: level1);
            var level3 = Category.Create("Sportswear", parent: level2);
            var level4 = Category.Create("Running", parent: level3);

            var level5 = Category.Create("Shoes", parent: level4);

            using (new AssertionScope())
            {
                level5.Parent.Should().BeSameAs(level4);
                level5.TopLevel.Should().BeSameAs(level1);
                level5.Depth.Should().Be(4);
                level5.Path.Should().Be("Gleison › Clothes › Sportswear › Running › Shoes");
                level1.Depth.Should().Be(0);
                level1.Path.Should().Be("Gleison");
            }
        }

        [Fact]
        public void Create_NameWithTheSeparator_Throws()
        {
            var act = () => Category.Create("Gleison › Clothes");

            act.Should().Throw<ArgumentException>().WithMessage("A category name can't contain ›.");
        }

        [Fact]
        public void Update_NameWithTheSeparator_ThrowsAndKeepsTheName()
        {
            var category = Category.Create("Mercado");

            var act = () => category.Update("Mercado›Feira", active: true, isInvestment: false, isTithe: false);

            using (new AssertionScope())
            {
                act.Should().Throw<ArgumentException>().WithMessage("A category name can't contain ›.");
                category.Name.Should().Be("Mercado");
            }
        }

        [Fact]
        public void Create_UnderTheTitheCategory_IsTitheAndIgnoresTheFlagsPassed()
        {
            var dizimo = Category.Create("Dizimo", isTithe: true);
            var investimento = Category.Create("Investimento", isInvestment: true);

            var offer = Category.Create("Offer", isInvestment: true, isTithe: false, parent: dizimo);
            var funds = Category.Create("Funds", parent: investimento);

            using (new AssertionScope())
            {
                offer.IsTithe.Should().BeTrue();
                offer.IsInvestment.Should().BeFalse();
                funds.IsInvestment.Should().BeTrue();
                funds.IsTithe.Should().BeFalse();
            }
        }

        [Fact]
        public void Update_SubLevelWithFlags_KeepsReportingItsTopLevelFlags()
        {
            var gleison = Category.Create("Gleison");
            var clothes = Category.Create("Clothes", parent: gleison);

            clothes.Update("Clothes", active: true, isInvestment: true, isTithe: true);

            using (new AssertionScope())
            {
                clothes.IsInvestment.Should().BeFalse();
                clothes.IsTithe.Should().BeFalse();
            }
        }

        [Fact]
        public void TopLevelFlagChange_IsReportedByItsSubLevels()
        {
            var casa = Category.Create("Casa");
            var repairs = Category.Create("Repairs", parent: casa);

            casa.Update("Casa", active: true, isInvestment: false, isTithe: true);

            repairs.IsTithe.Should().BeTrue();
        }

        [Fact]
        public void IsEffectivelyActive_FollowsEveryAncestor()
        {
            var gleison = Category.Create("Gleison");
            var clothes = Category.Create("Clothes", parent: gleison);
            var sportswear = Category.Create("Sportswear", parent: clothes);

            gleison.Update("Gleison", active: false, isInvestment: false, isTithe: false);

            using (new AssertionScope())
            {
                sportswear.Active.Should().BeTrue();
                sportswear.IsEffectivelyActive.Should().BeFalse();
                clothes.IsEffectivelyActive.Should().BeFalse();
            }
        }

        [Fact]
        public void MoveTo_ItselfOrADescendant_ThrowsAndKeepsTheParent()
        {
            var gleison = Category.Create("Gleison");
            var clothes = Category.Create("Clothes", parent: gleison);
            var sportswear = Category.Create("Sportswear", parent: clothes);

            var toItself = () => clothes.MoveTo(clothes);
            var toDescendant = () => clothes.MoveTo(sportswear);

            using (new AssertionScope())
            {
                toItself.Should().Throw<ArgumentException>().WithMessage("A category can't be moved under itself or one of its sub-categories.");
                toDescendant.Should().Throw<ArgumentException>().WithMessage("A category can't be moved under itself or one of its sub-categories.");
                clothes.Parent.Should().BeSameAs(gleison);
            }
        }

        [Fact]
        public void MoveTo_OutOfTheTitheTree_ThrowsAndKeepsTheParent()
        {
            var dizimo = Category.Create("Dizimo", isTithe: true);
            var casa = Category.Create("Casa");
            var offer = Category.Create("Offer", parent: dizimo);

            var toCasa = () => offer.MoveTo(casa);
            var toTopLevel = () => offer.MoveTo(null);

            using (new AssertionScope())
            {
                toCasa.Should().Throw<ArgumentException>()
                    .WithMessage("Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead.");
                toTopLevel.Should().Throw<ArgumentException>()
                    .WithMessage("Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead.");
                offer.Parent.Should().BeSameAs(dizimo);
            }
        }

        [Fact]
        public void MoveTo_FlaggedTopLevelUnderAnotherCategory_ThrowsAndKeepsItsFlags()
        {
            var investimento = Category.Create("Investimento", isInvestment: true);
            var casa = Category.Create("Casa");

            var act = () => investimento.MoveTo(casa);

            using (new AssertionScope())
            {
                act.Should().Throw<ArgumentException>()
                    .WithMessage("Moving Investimento into Casa would change whether its expenses count as investment. Change the category on those expenses instead.");
                investimento.Parent.Should().BeNull();
                investimento.IsInvestment.Should().BeTrue();
            }
        }

        [Fact]
        public void MoveTo_UnflaggedCategories_MovesWithItsSubLevels()
        {
            var gleison = Category.Create("Gleison");
            var ariana = Category.Create("Ariana");
            var clothes = Category.Create("Clothes", parent: gleison);
            var sportswear = Category.Create("Sportswear", parent: clothes);

            clothes.MoveTo(ariana);
            var toTopLevel = () => sportswear.MoveTo(null);

            using (new AssertionScope())
            {
                sportswear.Path.Should().Be("Ariana › Clothes › Sportswear");
                toTopLevel.Should().NotThrow();
                sportswear.Parent.Should().BeNull();
                sportswear.IsInvestment.Should().BeFalse();
                sportswear.IsTithe.Should().BeFalse();
            }
        }

        [Fact]
        public void AttachStoredParent_UnderTheTitheCategory_AttachesWithoutTheMoveRule()
        {
            var dizimo = Category.Create("Dizimo", isTithe: true);
            var offer = Category.Create("Offer", isTithe: true);

            offer.AttachStoredParent(dizimo);

            using (new AssertionScope())
            {
                offer.Parent.Should().BeSameAs(dizimo);
                offer.IsTithe.Should().BeTrue();
            }
        }

        [Fact]
        public void AttachStoredParent_ThenMoveToTheTopLevel_DropsTheFlagsStoredOnTheSubLevel()
        {
            var casa = Category.Create("Casa");
            var old = Category.Create("Old", isInvestment: true);

            old.AttachStoredParent(casa);
            old.MoveTo(null);

            using (new AssertionScope())
            {
                old.Parent.Should().BeNull();
                old.IsInvestment.Should().BeFalse();
            }
        }

        [Fact]
        public void IsSelfOrDescendantOf_IsTrueForItselfAndItsAncestorsOnly()
        {
            var reserva = Category.Create("Reserva");
            var emergency = Category.Create("Emergency", parent: reserva);
            var casa = Category.Create("Casa");

            using (new AssertionScope())
            {
                emergency.IsSelfOrDescendantOf(reserva).Should().BeTrue();
                reserva.IsSelfOrDescendantOf(reserva).Should().BeTrue();
                reserva.IsSelfOrDescendantOf(emergency).Should().BeFalse();
                emergency.IsSelfOrDescendantOf(casa).Should().BeFalse();
            }
        }
    }
}
