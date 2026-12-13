using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL;
using PCLCS;

namespace PCLLK.Tests
{
    [TestClass]
    public class FileAndServerTests
    {
        private string CreateTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "PCLLK_Tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        [TestMethod]
        public void ZipSafety_BlocksPathTraversalAndEnforcesLimits()
        {
            string dir = CreateTempDir();
            try
            {
                byte[] zipBytes;
                using (var ms = new MemoryStream())
                {
                    using (var za = new ZipArchive(ms, ZipArchiveMode.Create, true))
                    {
                        var safe = za.CreateEntry("mods/good.txt");
                        using (var w = new StreamWriter(safe.Open(), Encoding.UTF8))
                            w.Write("ok");

                        var evil = za.CreateEntry("../../outside.txt");
                        using (var w = new StreamWriter(evil.Open(), Encoding.UTF8))
                            w.Write("bad");
                    }
                    zipBytes = ms.ToArray();
                }

                string blocked = null;
                ZipSafetyCore.ExtractZipBytesSafely(zipBytes, dir, MaxEntries: 10, MaxUncompressedBytes: 1024 * 1024,
                    OnPathTraversalBlocked: p => blocked = p);

                Assert.IsTrue(File.Exists(Path.Combine(dir, "mods", "good.txt")));
                Assert.AreEqual("../../outside.txt", blocked);
                Assert.IsFalse(File.Exists(Path.GetFullPath(Path.Combine(dir, "..", "..", "outside.txt"))));

                bool threw = false;
                try
                {
                    ZipSafetyCore.ExtractZipBytesSafely(zipBytes, dir, MaxEntries: 1, MaxUncompressedBytes: 1024 * 1024);
                }
                catch (InvalidDataException)
                {
                    threw = true;
                }
                Assert.IsTrue(threw, "Expected MaxEntries limit to throw InvalidDataException.");
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [TestMethod]
        public void InstanceDiff_ComparesModsConfigsAndExtractsSuspiciousLogLines()
        {
            string dirA = CreateTempDir();
            string dirB = CreateTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(dirA, "mods"));
                Directory.CreateDirectory(Path.Combine(dirB, "mods"));
                File.WriteAllText(Path.Combine(dirA, "mods", "same.jar"), "same-bytes");
                File.WriteAllText(Path.Combine(dirB, "mods", "same.jar"), "same-bytes");
                File.WriteAllText(Path.Combine(dirA, "mods", "onlyA.jar"), "a");
                File.WriteAllText(Path.Combine(dirB, "mods", "onlyB.jar"), "b");

                var diff = InstanceDiffCore.CompareModAndConfigFolders(dirA, dirB);
                Assert.AreEqual(1, diff.ExactModCount);
                Assert.AreEqual(1, diff.OnlyInCurrentMods.Count);
                Assert.AreEqual(1, diff.OnlyInOtherMods.Count);
                Assert.AreEqual("onlyA.jar", diff.OnlyInCurrentMods[0]);
                Assert.AreEqual("onlyB.jar", diff.OnlyInOtherMods[0].FileName);

                var suspicious = InstanceDiffCore.ExtractSuspiciousLogLines(new[]
                {
                    "[12:00:00] [main/INFO]: Starting game",
                    "[12:00:01] [main/ERROR]: Failed to load mixin config foo.mixins.json",
                    "[12:00:02] [main/FATAL]: Mixin apply failed for mod bar"
                });
                Assert.AreEqual(2, suspicious.Count);
            }
            finally
            {
                if (Directory.Exists(dirA)) Directory.Delete(dirA, true);
                if (Directory.Exists(dirB)) Directory.Delete(dirB, true);
            }
        }

        [TestMethod]
        public void OptionsKeybind_DetectsConflictsUnbindsWithBackupAndMigratesScope()
        {
            string dir = CreateTempDir();
            try
            {
                string src = Path.Combine(dir, "src_options.txt");
                string dst = Path.Combine(dir, "dst_options.txt");
                File.WriteAllLines(src, new[]
                {
                    "fov:0.8",
                    "key_key.forward:key.keyboard.w",
                    "key_mod.example.skill:key.keyboard.w",
                    "soundCategory_master:0.5"
                });
                File.WriteAllLines(dst, new[]
                {
                    "fov:0.5",
                    "renderDistance:12"
                });

                Assert.AreEqual("keybinds", OptionsKeybindCore.ClassifyOptionKey("key_key.jump"));
                Assert.AreEqual("audio", OptionsKeybindCore.ClassifyOptionKey("soundCategory_music"));

                var conflicts = OptionsKeybindCore.DetectKeybindConflicts(src);
                Assert.AreEqual(1, conflicts.Count);
                Assert.AreEqual("key.keyboard.w", conflicts[0].NormalizedKey);

                var unbound = OptionsKeybindCore.UnbindNonVanillaConflicts(src);
                Assert.AreEqual(1, unbound.UnboundCount);
                Assert.IsTrue(File.Exists(unbound.BackupPath));
                Assert.AreEqual(0, OptionsKeybindCore.DetectKeybindConflicts(src).Count);

                var migrated = OptionsKeybindCore.MigrateOptionsTxt(src, dst, "keybinds");
                Assert.IsTrue(migrated.MigratedCount >= 2);
                string dstText = File.ReadAllText(dst);
                Assert.IsTrue(dstText.Contains("renderDistance:12"));
                Assert.IsTrue(dstText.Contains("key_key.forward:key.keyboard.w"));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [TestMethod]
        public void ServerConfigAndPlugin_ParsesMemoryBuildsFlagsAndFindsMissingDeps()
        {
            Assert.AreEqual(4096, ServerConfigAndPluginCore.ParseMemoryToMb("4G"));
            Assert.AreEqual(1536, ServerConfigAndPluginCore.ParseMemoryToMb("1536M"));
            Assert.IsTrue(ServerConfigAndPluginCore.BuildJvmPresetFlags("Aikar", 12288).Contains("G1NewSizePercent=40"));
            Assert.IsFalse(ServerConfigAndPluginCore.BuildJvmPresetFlags("GenerationalZGC", 8192, 23).Contains("+ZGenerational"));
            Assert.IsTrue(ServerConfigAndPluginCore.BuildJvmPresetFlags("GenerationalZGC", 8192, 21).Contains("+ZGenerational"));

            string serverDir = CreateTempDir();
            try
            {
                string pluginsDir = Path.Combine(serverDir, "plugins");
                Directory.CreateDirectory(pluginsDir);
                string jarPath = Path.Combine(pluginsDir, "MyAddon.jar");
                using (var fs = new FileStream(jarPath, FileMode.Create))
                using (var za = new ZipArchive(fs, ZipArchiveMode.Create))
                {
                    var yml = za.CreateEntry("plugin.yml");
                    using (var w = new StreamWriter(yml.Open(), Encoding.UTF8))
                    {
                        w.WriteLine("name: MyAddon");
                        w.WriteLine("version: 1.0.0");
                        w.WriteLine("depend: [Vault]");
                    }
                }

                var plugins = ServerConfigAndPluginCore.InspectServerPluginsDir(serverDir);
                Assert.AreEqual(1, plugins.Count);
                var missing = ServerConfigAndPluginCore.FindMissingPluginDependencies(plugins);
                Assert.AreEqual(1, missing.Count);
                Assert.IsTrue(missing[0].Contains("Vault"));

                var smooth = ServerConfigAndPluginCore.BuildOptimizationPreset("smooth");
                ServerConfigAndPluginCore.SavePerformanceConfig(serverDir, smooth, AllowCreatePluginYaml: false);
                var reloaded = ServerConfigAndPluginCore.LoadPerformanceConfig(serverDir);
                Assert.AreEqual(6, reloaded.SimulationDistance);
                Assert.AreEqual(0, reloaded.SpawnProtection);
            }
            finally
            {
                if (Directory.Exists(serverDir)) Directory.Delete(serverDir, true);
            }
        }

        [TestMethod]
        public void MapArtAndPreset_GeneratesValidSchematicsAndPresetJsonRoundTrip()
        {
            string dir = CreateTempDir();
            try
            {
                string imgPath = Path.Combine(dir, "tiny.png");
                using (var bmp = new Bitmap(8, 8))
                {
                    for (int y = 0; y < 8; y++)
                        for (int x = 0; x < 8; x++)
                            bmp.SetPixel(x, y, (x + y) % 2 == 0 ? Color.Red : Color.White);
                    bmp.Save(imgPath, ImageFormat.Png);
                }

                var art = MapArtSchematicCore.ConvertImageToMapArt(imgPath, 8, 8, SurvivalOnly: true, UseDithering: false);
                Assert.AreEqual(8, art.Width);
                Assert.AreEqual(8, art.Height);
                Assert.IsTrue(art.Counts.Count > 0);

                string litematicPath = Path.Combine(dir, "test.litematic");
                string nbtPath = Path.Combine(dir, "test.nbt");
                MapArtSchematicCore.ExportToLitematic(art, litematicPath, "UnitTest");
                MapArtSchematicCore.ExportToStructureNbt(art, nbtPath);
                Assert.IsTrue(new FileInfo(litematicPath).Length > 20);
                Assert.IsTrue(new FileInfo(nbtPath).Length > 20);

                var pack = new ModPreset.ModPresetPack
                {
                    Name = "Test Pack",
                    Description = "Roundtrip test"
                };
                pack.Items.Add(new ModPreset.PresetResourceItem
                {
                    ProjectId = "AANobbMI",
                    Platform = (int)ResourcePlatforms.Modrinth,
                    ResourceType = (int)ResourceTypes.Mod,
                    Title = "Sodium"
                });

                string code = ModPreset.ExportPresetShareCode(pack);
                var imported = ModPreset.ImportPresetFromText(code);
                Assert.IsTrue(string.IsNullOrEmpty(imported.ErrorMsg), imported.ErrorMsg);
                Assert.AreEqual("Test Pack", imported.Pack.Name);
                Assert.AreEqual(1, imported.Pack.Items.Count);
                Assert.AreEqual("Sodium", imported.Pack.Items[0].Title);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }
    }
}
