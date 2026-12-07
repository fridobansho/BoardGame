namespace BoardGame.Tests
{
    using System;
    using BoardGame.Library.Implementations;
    using BoardGame.Web.Services;
    using NUnit.Framework;

    [SetUpFixture]
    public class TestAddonSetup
    {
        [OneTimeSetUp]
        public void LoadAddonsForTests()
        {
            var dir = AddonCatalogService.ResolveAddonsDirectory(AppContext.BaseDirectory, "addons");
            AddonCatalogService.LoadFromDirectory(GamePluginRegistry.Default, dir, new AddonsOptions());
        }
    }
}
