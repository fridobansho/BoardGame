namespace BoardGame.Tests.Implementations
{
    using System;
    using System.IO;
    using BoardGame.Library.Implementations;
    using BoardGame.Web.Services;
    using NUnit.Framework;
    using Shouldly;

    [TestFixture]
    public class AddonLoaderShould
    {
        private string _tempDir = null!;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), $"bg-addon-loader-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }

        private void WriteManifest(string folder, string json)
        {
            var dir = Path.Combine(_tempDir, folder);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "addon.manifest.json"), json);
        }

        [Test]
        public void RejectInvalidPackIdAndPathTraversalInManifest()
        {
            WriteManifest("bad-id", """
                { "id": "../evil", "name": "Bad", "version": "1.0.0", "assembly": "evil.dll" }
                """);
            WriteManifest("bad-asm", """
                { "id": "bad-asm", "name": "Bad Asm", "version": "1.0.0", "assembly": "../escape.dll" }
                """);
            WriteManifest("bad-script", """
                { "id": "bad-script", "name": "Bad Script", "version": "1.0.0", "assembly": "missing.dll", "scripts": ["../../evil.js"], "styles": ["/abs.css"] }
                """);

            var reg = GamePluginRegistry.CreateCoreRegistry();
            var catalog = AddonCatalogService.LoadFromDirectory(reg, _tempDir, new AddonsOptions());

            catalog.LoadedPacks.ShouldBeEmpty();
            reg.GetAllPlugins().Count.ShouldBe(5);
        }

        [Test]
        public void TolerateMalformedJsonAndCorruptAssembly()
        {
            WriteManifest("broken-json", "{ not valid json !!!");
            WriteManifest("corrupt-dll", """
                { "id": "corrupt-dll", "name": "Corrupt", "version": "1.0.0", "assembly": "fake.dll" }
                """);
            File.WriteAllBytes(Path.Combine(_tempDir, "corrupt-dll", "fake.dll"), new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });

            var reg = GamePluginRegistry.CreateCoreRegistry();
            var catalog = AddonCatalogService.LoadFromDirectory(reg, _tempDir, new AddonsOptions());

            catalog.LoadedPacks.ShouldBeEmpty();
            reg.GetAllPlugins().Count.ShouldBe(5);
        }

        [Test]
        public void RespectDisabledPacksAndEnabledByDefaultFalse()
        {
            WriteManifest("disabled-by-manifest", """
                { "id": "disabled-manifest", "name": "Disabled", "version": "1.0.0", "assembly": "none.dll", "enabledByDefault": false }
                """);
            WriteManifest("disabled-by-opt", """
                { "id": "disabled-opt", "name": "Disabled Opt", "version": "1.0.0", "assembly": "none.dll", "enabledByDefault": true }
                """);

            var reg = GamePluginRegistry.CreateCoreRegistry();
            var opts = new AddonsOptions { DisabledPacks = new() { "disabled-opt" } };
            var catalog = AddonCatalogService.LoadFromDirectory(reg, _tempDir, opts);

            catalog.LoadedPacks.ShouldBeEmpty();
        }

        [Test]
        public void ReturnEmptyCatalogForMissingDirectory()
        {
            var reg = GamePluginRegistry.CreateCoreRegistry();
            var catalog = AddonCatalogService.LoadFromDirectory(reg, Path.Combine(_tempDir, "does-not-exist"), new AddonsOptions());

            catalog.LoadedPacks.ShouldBeEmpty();
            catalog.BuildCatalog(reg).Games.Count.ShouldBe(5);
        }
    }
}
