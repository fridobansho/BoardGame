namespace BoardGame.Tests.Implementations
{
    using System;
    using System.Linq;
    using BoardGame.Library.Implementations;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class AddonLoaderShould
    {
        [Test]
        public void LoadAllEnabledAddonPacksAndBuildDynamicCatalog()
        {
            var registry = GamePluginRegistry.CreateCoreRegistry();
            registry.GetAllPlugins().Count.ShouldBe(5);

            var addonsDir = AddonCatalogService.ResolveAddonsDirectory(AppContext.BaseDirectory, "addons");
            addonsDir.ShouldNotBeNull();

            var service = AddonCatalogService.LoadFromDirectory(registry, addonsDir, new AddonsOptions());
            service.LoadedPacks.Count.ShouldBe(6);

            var catalog = service.BuildCatalog(registry);
            catalog.Games.Count.ShouldBe(24); // 5 core + 19 addon games
            catalog.Categories.Select(c => c.Id).ShouldContain("alignment");
            catalog.Categories.Select(c => c.Id).ShouldContain("strategy");
            catalog.Categories.Select(c => c.Id).ShouldContain("puzzles");
            catalog.Categories.Select(c => c.Id).ShouldContain("race");
            catalog.Categories.Select(c => c.Id).ShouldContain("card");
            catalog.Categories.Select(c => c.Id).ShouldContain("deduction");
            catalog.Categories.Select(c => c.Id).ShouldContain("territory");

            var bg = catalog.Games.Single(g => g.Id == "backgammon");
            bg.PackId.ShouldBe("race-dice");
            bg.IsBuiltIn.ShouldBeFalse();

            var c4 = catalog.Games.Single(g => g.Id == "connect4");
            c4.PackId.ShouldBe("core");
            c4.IsBuiltIn.ShouldBeTrue();

            service.LoadedPacks.SelectMany(p => p.Scripts).ShouldContain("/addons/race-dice/js/backgammon.js");
            service.LoadedPacks.SelectMany(p => p.Styles).ShouldContain("/addons/card-games/css/cards.css");
        }

        [Test]
        public void RespectDisabledPacksAndEnabledPacksFilters()
        {
            var addonsDir = AddonCatalogService.ResolveAddonsDirectory(AppContext.BaseDirectory, "addons");
            addonsDir.ShouldNotBeNull();

            var reg1 = GamePluginRegistry.CreateCoreRegistry();
            AddonCatalogService.LoadFromDirectory(reg1, addonsDir, new AddonsOptions
            {
                DisabledPacks = { "card-games", "deduction" }
            });
            reg1.TryGetPlugin("klondike", out _).ShouldBeFalse();
            reg1.TryGetPlugin("battleship", out _).ShouldBeFalse();
            reg1.TryGetPlugin("backgammon", out _).ShouldBeTrue();

            var reg2 = GamePluginRegistry.CreateCoreRegistry();
            AddonCatalogService.LoadFromDirectory(reg2, addonsDir, new AddonsOptions
            {
                EnabledPacks = { "race-dice" }
            });
            reg2.TryGetPlugin("backgammon", out _).ShouldBeTrue();
            reg2.TryGetPlugin("klondike", out _).ShouldBeFalse();
            reg2.GetAllPlugins().Count.ShouldBe(7); // 5 core + 2 race-dice
        }
    }
}
