using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using PCL;

namespace PCLLK.Tests
{
    [TestClass]
    public class CoreLogicTests
    {
        private static string FindRepoRoot()
        {
            var dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 6; i++)
            {
                if (File.Exists(Path.Combine(dir, "Plain Craft Launcher 2.sln")))
                    return dir;
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            throw new DirectoryNotFoundException("Could not locate repository root from test base directory.");
        }

        [TestMethod]
        public void GitHubRelease_CompareSemVer_HandlesPrefixAndPreRelease()
        {
            Assert.IsTrue(GitHubReleaseCheckCore.CompareSemVer("v1.2.0", "1.1.9") > 0);
            Assert.AreEqual(0, GitHubReleaseCheckCore.CompareSemVer("v 1.2.0", "1.2.0.0"));
            Assert.IsTrue(GitHubReleaseCheckCore.CompareSemVer("1.2.0", "1.2.0-beta.1") > 0);
            Assert.IsTrue(GitHubReleaseCheckCore.CompareSemVer("1.2.0-alpha", "1.2.0-beta") < 0);
        }

        [TestMethod]
        public void GitHubRelease_IsAllowedGitHubReleaseUrl_RejectsThirdPartyProxiesAndHttp()
        {
            Assert.IsTrue(GitHubReleaseCheckCore.IsAllowedGitHubReleaseUrl("https://github.com/Luo-Jacob/PCL-Linking/releases/tag/v1.2.0"));
            Assert.IsTrue(GitHubReleaseCheckCore.IsAllowedGitHubReleaseUrl("https://objects.githubusercontent.com/github-production-release-asset/PCLLK.exe"));
            Assert.IsFalse(GitHubReleaseCheckCore.IsAllowedGitHubReleaseUrl("http://github.com/Luo-Jacob/PCL-Linking/releases"));
            Assert.IsFalse(GitHubReleaseCheckCore.IsAllowedGitHubReleaseUrl("https://ghfast.top/https://github.com/Luo-Jacob/PCL-Linking/releases/download/v1.2.0/PCLLK.exe"));
            Assert.IsFalse(GitHubReleaseCheckCore.IsAllowedGitHubReleaseUrl("https://evil.example.com/PCLLK.exe"));
            Assert.IsFalse(GitHubReleaseCheckCore.IsAllowedGitHubReleaseUrl(""));
        }

        [TestMethod]
        public void GitHubRelease_ParseLatestReleaseJson_ExtractsExeAssetAndSanitizesForeignDownloadUrl()
        {
            string json = @"{
                ""tag_name"": ""v1.3.0"",
                ""name"": ""PCL Linking v1.3.0"",
                ""html_url"": ""https://github.com/Luo-Jacob/PCL-Linking/releases/tag/v1.3.0"",
                ""published_at"": ""2026-12-12T10:00:00Z"",
                ""body"": ""Release notes"",
                ""assets"": [
                    {
                        ""name"": ""PCLLK.exe"",
                        ""size"": 6900000,
                        ""digest"": ""sha256:abcdef0123456789"",
                        ""browser_download_url"": ""https://github.com/Luo-Jacob/PCL-Linking/releases/download/v1.3.0/PCLLK.exe""
                    }
                ]
            }";
            var res = GitHubReleaseCheckCore.ParseLatestReleaseJson(json, "1.2.0");
            Assert.IsTrue(res.HasUpdate);
            Assert.AreEqual("v1.3.0", res.LatestTag);
            Assert.AreEqual("PCLLK.exe", res.AssetName);
            Assert.AreEqual(6900000, res.AssetSizeBytes);
            Assert.AreEqual("abcdef0123456789", res.AssetSha256);
            Assert.IsTrue(res.AssetDownloadUrl.StartsWith("https://github.com/", StringComparison.Ordinal));
        }

        [TestMethod]
        public void Localization_EnUsJson_IsValidAndTranslatesDynamicAndUiKeys()
        {
            string jsonPath = Path.Combine(FindRepoRoot(), "Plain Craft Launcher 2", "Resources", "en-US.json");
            Assert.IsTrue(File.Exists(jsonPath), $"Missing localization file: {jsonPath}");

            string rawJson = File.ReadAllText(jsonPath);
            var parsed = JObject.Parse(rawJson);
            Assert.IsTrue(parsed.Properties().Count() > 1000, "Expected en-US.json to contain core dictionary entries.");
            foreach (var prop in parsed.Properties())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(prop.Name), "Empty localization key found.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(prop.Value?.ToString()), $"Blank translation value for key: {prop.Name}");
            }

            var prevLang = LocalizationCore.CurrentLanguage;
            try
            {
                LocalizationCore.LoadTranslationsFromJson(rawJson);
                LocalizationCore.CurrentLanguage = LocalizationCore.LauncherLanguage.ChineseSimplified;
                Assert.AreEqual("实用工具集", LocalizationCore.TranslateText("实用工具集"));

                LocalizationCore.CurrentLanguage = LocalizationCore.LauncherLanguage.English;
                Assert.AreEqual("Mods", LocalizationCore.TranslateText("Mod 相关"));
                Assert.AreEqual("Friends (3)", LocalizationCore.TranslateText("好友 (3)"));
                Assert.AreEqual("Resource Pack", LocalizationCore.TranslateText("资源包"));
                Assert.AreEqual("Instance Settings - 1.21.1", LocalizationCore.TranslateText("实例设置 - 1.21.1"));
                Assert.AreEqual("Expand All", LocalizationCore.TranslateText("全部展开"));
                Assert.AreEqual("Collapse All", LocalizationCore.TranslateText("全部收起"));
                Assert.AreEqual("Open Java Manager", LocalizationCore.TranslateText("打开 Java 环境管理"));
                Assert.AreEqual("Showing 2 / 8 matching tools (clear search to restore).",
                    LocalizationCore.TranslateText("已筛选出 2 / 8 个匹配工具（清空搜索框即可恢复原状态）。"));
                Assert.AreEqual("Analysis complete (crash.txt).",
                    LocalizationCore.TranslateText("已完成分析（crash.txt）。"));
                Assert.AreEqual("PCL Linking v 1.2.0 · Forked from PCL 2.14.0.0 Open Source",
                    LocalizationCore.TranslateText("PCL Linking修改版 v 1.2.0 · 基于 PCL 2.14.0.0 开源版二次开发"));
                Assert.IsFalse(LocalizationCore.ContainsCjk("Pure ASCII Check 123"));
                Assert.IsTrue(LocalizationCore.ContainsCjk("包含汉字"));
            }
            finally
            {
                LocalizationCore.CurrentLanguage = prevLang;
            }
        }

        [TestMethod]
        public void McCalc_DistanceAndChestShulkerConversions_AreAccurate()
        {
            var d = PageToolsMcCalc.ComputeDistanceMetrics(0, 64, 0, 3, 64, 4);
            Assert.AreEqual(5.0, d.Dist2D, 1e-6);
            Assert.AreEqual(5.0, d.Dist3D, 1e-6);
            Assert.AreEqual(7.0, d.Manhattan2D, 1e-6);
            Assert.AreEqual(5.0 / 8.0, d.Nether2D, 1e-6);

            long total = 2 * PageToolsMcCalc.BlocksPerChestBox + 5 * PageToolsMcCalc.BlocksPerShulker + 3 * PageToolsMcCalc.BlocksPerStack + 17;
            var parts = PageToolsMcCalc.DecomposeStorageBlocks(total);
            Assert.AreEqual(2L, parts.Boxes);
            Assert.AreEqual(5L, parts.Shulkers);
            Assert.AreEqual(3L, parts.Stacks);
            Assert.AreEqual(17L, parts.Singles);
            Assert.AreEqual(total, PageToolsMcCalc.ComposeStorageBlocks(parts.Boxes, parts.Shulkers, parts.Stacks, parts.Singles));
        }

        private static T AssertThrows<T>(Action action) where T : Exception
        {
            try
            {
                action();
            }
            catch (T ex)
            {
                return ex;
            }
            Assert.Fail($"Expected exception {typeof(T).Name} was not thrown.");
            return null;
        }

        [TestMethod]
        public void McCalc_StorageConversion_RejectsNegativesAndOverflow()
        {
            AssertThrows<ArgumentOutOfRangeException>(() => PageToolsMcCalc.DecomposeStorageBlocks(-1));
            AssertThrows<ArgumentOutOfRangeException>(() => PageToolsMcCalc.ComposeStorageBlocks(-1, 0, 0, 0));
            AssertThrows<OverflowException>(() => PageToolsMcCalc.ComposeStorageBlocks(long.MaxValue, 0, 0, 0));
        }

        [TestMethod]
        public void CrashAnalyzer_DetectFixKindsFromText_IdentifiesExpectedRemediationTargets()
        {
            var javaFixes = CrashAnalyzer.DetectFixKindsFromText("java.lang.UnsupportedClassVersionError: compiled by a more recent version (class file version 65.0)");
            CollectionAssert.Contains(javaFixes, "java");

            var modFixes = CrashAnalyzer.DetectFixKindsFromText("ModResolutionException: Missing dependencies: fabric-api");
            CollectionAssert.Contains(modFixes, "mod_download");
            CollectionAssert.Contains(modFixes, "mod_manage");

            var memFixes = CrashAnalyzer.DetectFixKindsFromText("java.lang.OutOfMemoryError: Java heap space");
            CollectionAssert.Contains(memFixes, "memory");
        }

        [TestMethod]
        public void Scaffolding_RoomCode_GenerationValidationAndExtractionWork()
        {
            for (int i = 0; i < 8; i++)
            {
                string code = ScaffoldingProtocolCore.GenerateRoomCode();
                Assert.IsTrue(ScaffoldingProtocolCore.IsTerracottaCode(code));
                Assert.IsNull(ScaffoldingProtocolCore.ValidateRoomCode(code), $"Expected valid code, got error for {code}");
                string netName = ScaffoldingProtocolCore.GetEasyTierNetworkName(code);
                string secret = ScaffoldingProtocolCore.GetEasyTierNetworkSecret(code);
                Assert.IsTrue(netName.StartsWith("scaffolding-mc-"));
                Assert.AreEqual(24, netName.Length);
                Assert.AreEqual(9, secret.Length);

                string outCode = "";
                string outVerify = "";
                Assert.IsTrue(EasyTierNetworkCore.TryExtractInviteFromText($"快来联机！房间号 【{code.ToLowerInvariant()}】", ref outCode, ref outVerify));
                Assert.AreEqual(code, outCode);
            }

            Assert.IsNotNull(ScaffoldingProtocolCore.ValidateRoomCode("U/ABCD-EFGH-IJKL-MNOP")); // contains I and O
            string sample = ScaffoldingProtocolCore.GenerateRoomCode();
            char lastCh = sample[sample.Length - 1];
            int idx = ScaffoldingProtocolCore.RoomAlphabet.IndexOf(lastCh);
            char nextCh = ScaffoldingProtocolCore.RoomAlphabet[(idx + 1) % ScaffoldingProtocolCore.RoomAlphabet.Length];
            string bad = sample.Substring(0, sample.Length - 1) + nextCh;
            Assert.IsNotNull(ScaffoldingProtocolCore.ValidateRoomCode(bad));

            int scafPort = 0;
            Assert.IsTrue(ScaffoldingProtocolCore.TryParseScaffoldingHostPort("scaffolding-mc-server-41234", ref scafPort));
            Assert.AreEqual(41234, scafPort);
            Assert.AreEqual("10.144.144.1", ScaffoldingProtocolCore.StripCidrSuffix("10.144.144.1/24"));
        }

        [TestMethod]
        public void Scaffolding_HostAndGuestClient_LoopbackProtocolsWork()
        {
            using (var host = new ScaffoldingProtocolCore.ScaffoldingHostServer(0, 0, "TestHost", "host-machine-1"))
            {
                host.Start();
                Assert.IsTrue(host.Port > 0);
                Assert.IsTrue(ScaffoldingProtocolCore.ScaffoldingGuestClient.Ping("127.0.0.1", host.Port));

                var protocols = ScaffoldingProtocolCore.ScaffoldingGuestClient.QueryProtocols("127.0.0.1", host.Port);
                CollectionAssert.Contains(protocols, "c:server_port");
                CollectionAssert.Contains(protocols, "c:player_ping");

                // MinecraftPort == 0 -> status 32 -> returns 0
                Assert.AreEqual(0, ScaffoldingProtocolCore.ScaffoldingGuestClient.QueryServerPort("127.0.0.1", host.Port));

                host.MinecraftPort = 25565;
                Assert.AreEqual(25565, ScaffoldingProtocolCore.ScaffoldingGuestClient.QueryServerPort("127.0.0.1", host.Port));

                ScaffoldingProtocolCore.ScaffoldingGuestClient.SendPlayerPing("127.0.0.1", host.Port, "GuestOne", "guest-m1", "PCL Linking");
                var list = ScaffoldingProtocolCore.ScaffoldingGuestClient.QueryPlayerProfiles("127.0.0.1", host.Port);
                Assert.IsTrue(list.Any(p => p.Kind == "HOST" && p.Name == "TestHost"));
                Assert.IsTrue(list.Any(p => p.Kind == "GUEST" && p.Name == "GuestOne"));
            }
        }

        [TestMethod]
        public void CleanroomProfileCore_ParsesReleasesAndConvertsMultiMcPatch()
        {
            string releasesJson = @"[
                {
                    ""tag_name"": ""v0.3.20-alpha"",
                    ""prerelease"": true,
                    ""published_at"": ""2026-01-10T12:00:00Z"",
                    ""assets"": [
                        { ""name"": ""cleanroom-0.3.20-alpha-installer.jar"", ""browser_download_url"": ""https://example.com/cleanroom-installer.jar"" },
                        { ""name"": ""cleanroom-0.3.20-alpha-MMC.zip"", ""browser_download_url"": ""https://example.com/cleanroom-MMC.zip"" }
                    ]
                }
            ]";
            var releases = CleanroomProfileCore.ParseCleanroomReleasesJson(releasesJson);
            Assert.AreEqual(1, releases.Count);
            Assert.AreEqual("0.3.20-alpha", releases[0].VersionName);
            Assert.IsTrue(releases[0].IsPrerelease);
            Assert.AreEqual("https://example.com/cleanroom-installer.jar", releases[0].InstallerUrl);

            var patch = JObject.Parse(@"{
                ""mainClass"": ""net.minecraft.launchwrapper.Launch"",
                ""+tweakers"": [""net.minecraftforge.fml.common.launcher.FMLTweaker""],
                ""libraries"": [
                    { ""name"": ""com.cleanroommc:cleanroom:0.3.20-alpha"" }
                ]
            }");
            var profile = CleanroomProfileCore.ConvertMultiMcPatchToMojangProfile(patch, "0.3.20-alpha");
            Assert.AreEqual("cleanroom-0.3.20-alpha", profile["id"].ToString());
            Assert.AreEqual("1.12.2", profile["inheritsFrom"].ToString());
            Assert.IsTrue(profile["minecraftArguments"].ToString().Contains("FMLTweaker"));
            Assert.AreEqual(CleanroomProfileCore.CleanroomRepoUrl, profile["libraries"][0]["url"].ToString());
        }

        [TestMethod]
        public void LiveLogCore_DetectsLevelsAndSanitizesSensitiveData()
        {
            Assert.AreEqual(LiveLogCore.LiveLogLevel.Error, LiveLogCore.DetectLevel("[12:00:00] [main/ERROR]: Fatal crash"));
            Assert.AreEqual(LiveLogCore.LiveLogLevel.Warn, LiveLogCore.DetectLevel("[12:00:00] [Render thread/WARN]: Missing model"));
            Assert.AreEqual(LiveLogCore.LiveLogLevel.Info, LiveLogCore.DetectLevel("[12:00:00] [main/INFO]: Loading 42 mods"));

            string raw = "Launch --accessToken eyJhbGciOi.secret123 --uuid 111 Path=C:\\Users\\Alice\\AppData\\Roaming\\test.jar";
            string clean = LiveLogCore.SanitizeLogText(raw);
            Assert.IsFalse(clean.Contains("eyJhbGciOi.secret123"));
            Assert.IsFalse(clean.Contains("Alice"));
            Assert.IsTrue(clean.Contains("[REDACTED]"));
            Assert.IsTrue(clean.Contains("<USER>"));
        }

        [TestMethod]
        public void NetworkProxyCore_BuildsUrisAndConfiguresHandlersSafely()
        {
            var httpUri = NetworkProxyCore.BuildProxyUri(NetworkProxyCore.ProxyMode.Http, "127.0.0.1", 7890);
            Assert.AreEqual("http://127.0.0.1:7890/", httpUri.ToString());

            AssertThrows<ArgumentOutOfRangeException>(() => NetworkProxyCore.BuildProxyUri(NetworkProxyCore.ProxyMode.Http, "127.0.0.1", 70000));
            AssertThrows<ArgumentException>(() => NetworkProxyCore.BuildProxyUri(NetworkProxyCore.ProxyMode.Http, "   ", 7890));

            using (var directHandler = NetworkProxyCore.CreateHttpClientHandler(NetworkProxyCore.ProxyMode.Direct, "", 7890))
            {
                Assert.IsFalse(directHandler.UseProxy);
            }
            using (var httpHandler = NetworkProxyCore.CreateHttpClientHandler(NetworkProxyCore.ProxyMode.Http, "127.0.0.1", 7890))
            {
                Assert.IsTrue(httpHandler.UseProxy);
                Assert.IsNotNull(httpHandler.Proxy);
            }
            using (var socksHandler = NetworkProxyCore.CreateHttpClientHandler(NetworkProxyCore.ProxyMode.Socks5, "127.0.0.1", 10808))
            {
                Assert.IsTrue(socksHandler.UseProxy);
                Assert.IsNotNull(socksHandler.Proxy);
            }
            NetworkProxyCore.StopRelay();
        }

        [TestMethod]
        public void ModHardlinkPoolCore_ScansDeduplicatesAndRestoresHardlinks()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "pcllk_cas_test_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                string instA = Path.Combine(tempRoot, "versions", "InstA", "mods");
                string instB = Path.Combine(tempRoot, "versions", "InstB", "mods");
                string instC = Path.Combine(tempRoot, "versions", "InstC", "mods");
                string poolDir = Path.Combine(tempRoot, "PCL_ModPool");
                Directory.CreateDirectory(instA);
                Directory.CreateDirectory(instB);
                Directory.CreateDirectory(instC);

                byte[] payload = Enumerable.Repeat((byte)0x5A, 4096).ToArray();
                string modA = Path.Combine(instA, "example-mod.jar");
                string modB = Path.Combine(instB, "example-mod.jar");
                File.WriteAllBytes(modA, payload);
                File.WriteAllBytes(modB, payload);
                Assert.IsFalse(ModHardlinkPoolCore.AreSamePhysicalFile(modA, modB));

                var before = ModHardlinkPoolCore.ScanAllInstancesMods(tempRoot, poolDir);
                Assert.AreEqual(2, before.TotalModFiles);
                Assert.AreEqual(1, before.UniqueModCount);
                Assert.AreEqual(1, before.DuplicateFileCount);
                Assert.AreEqual(4096L, before.ReclaimableBytes);

                var dedup = ModHardlinkPoolCore.DeduplicateToPool(tempRoot, poolDir);
                Assert.AreEqual(0, dedup.Errors.Count);
                Assert.IsTrue(ModHardlinkPoolCore.AreSamePhysicalFile(modA, modB));

                string installedC = ModHardlinkPoolCore.InstallModFromLibrary(modA, instC, true, poolDir);
                Assert.IsTrue(ModHardlinkPoolCore.AreSamePhysicalFile(modA, installedC));

                var restored = ModHardlinkPoolCore.RestoreIndependentCopies(tempRoot, poolDir);
                Assert.AreEqual(0, restored.Errors.Count);
                Assert.IsFalse(ModHardlinkPoolCore.AreSamePhysicalFile(modA, modB));
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [TestMethod]
        public void ThirdPartyModpackCore_ParsesFtbAtLauncherAndTechnicJson()
        {
            var ids = ThirdPartyModpackCore.ParseFtbSearchJson(@"{""packs"": [101, 202]}");
            CollectionAssert.AreEqual(new[] { 101, 202 }, ids);

            var ftbPack = ThirdPartyModpackCore.ParseFtbPackDetailJson(@"{
                ""id"": 101,
                ""name"": ""FTB StoneBlock"",
                ""synopsis"": ""Stone world"",
                ""authors"": [{""name"": ""FTB Team""}],
                ""versions"": [{""id"": 55, ""name"": ""1.0.0"", ""targets"": [{""type"": ""game"", ""version"": ""1.20.1""}]}]
            }");
            Assert.AreEqual("FTB StoneBlock", ftbPack.Name);
            Assert.AreEqual("1.20.1", ftbPack.McVersion);

            var ftbManifest = ThirdPartyModpackCore.ParseFtbVersionManifestJson(@"{
                ""name"": ""1.0.0"",
                ""targets"": [
                    {""type"": ""game"", ""name"": ""minecraft"", ""version"": ""1.20.1""},
                    {""type"": ""modloader"", ""name"": ""forge"", ""version"": ""47.2.0""}
                ],
                ""files"": [
                    {""path"": ""mods/"", ""name"": ""test.jar"", ""url"": ""https://example.com/test.jar"", ""size"": 123, ""serveronly"": false},
                    {""path"": ""mods/"", ""name"": ""srv.jar"", ""url"": ""https://example.com/srv.jar"", ""size"": 100, ""serveronly"": true}
                ]
            }", "FTB StoneBlock");
            Assert.AreEqual("forge", ftbManifest.LoaderType);
            Assert.AreEqual(1, ftbManifest.Files.Count);

            var atlPacks = ThirdPartyModpackCore.ParseAtLauncherPacksJson(@"[{""name"": ""SkyFactory"", ""safeName"": ""SkyFactory"", ""type"": ""PUBLIC"", ""versions"": [{""version"": ""4.2.4"", ""minecraft"": ""1.12.2""}]}]");
            Assert.AreEqual(1, atlPacks.Count);
            Assert.AreEqual("1.12.2", atlPacks[0].McVersion);

            var techList = ThirdPartyModpackCore.ParseTechnicSearchJson(@"{""modpacks"": [{""slug"": ""tekkit-main"", ""name"": ""Tekkit""}]}");
            Assert.AreEqual("tekkit-main", techList[0].Id);
        }

        [TestMethod]
        public void ClientToServerPackCore_FiltersClientOnlyModsAndBuildsServerDir()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "pcllk_c2s_test_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                string instDir = Path.Combine(tempRoot, "client");
                string modsDir = Path.Combine(instDir, "mods");
                string cfgDir = Path.Combine(instDir, "config");
                string outDir = Path.Combine(tempRoot, "server");
                Directory.CreateDirectory(modsDir);
                Directory.CreateDirectory(cfgDir);
                File.WriteAllText(Path.Combine(cfgDir, "demo.toml"), "enable = true\n");

                using (var fs = new FileStream(Path.Combine(modsDir, "my-client-hud-1.0.jar"), FileMode.Create))
                using (var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
                {
                    var e = zip.CreateEntry("fabric.mod.json");
                    using var sw = new StreamWriter(e.Open(), System.Text.Encoding.UTF8);
                    sw.Write(@"{""id"":""myhud"",""environment"":""client""}");
                }

                using (var fs = new FileStream(Path.Combine(modsDir, "forge-render-only.jar"), FileMode.Create))
                using (var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
                {
                    var e = zip.CreateEntry("META-INF/mods.toml");
                    using var sw = new StreamWriter(e.Open(), System.Text.Encoding.UTF8);
                    sw.Write("modId=\"renderfix\"\nclientSideOnly=true\n");
                }

                using (var fs = new FileStream(Path.Combine(modsDir, "world-logic-2.0.jar"), FileMode.Create))
                using (var zip = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
                {
                    var e = zip.CreateEntry("fabric.mod.json");
                    using var sw = new StreamWriter(e.Open(), System.Text.Encoding.UTF8);
                    sw.Write(@"{""id"":""worldlogic"",""environment"":""*""}");
                }

                var summary = ClientToServerPackCore.BuildServerPack(instDir, outDir, "1.20.1", "Fabric 0.16.0", true, null, 6);
                Assert.AreEqual(3, summary.TotalScanned);
                Assert.AreEqual(1, summary.KeptCount);
                Assert.AreEqual(2, summary.ExcludedMods.Count);
                Assert.IsTrue(File.Exists(Path.Combine(outDir, "mods", "world-logic-2.0.jar")));
                Assert.IsFalse(File.Exists(Path.Combine(outDir, "mods", "my-client-hud-1.0.jar")));
                Assert.IsTrue(File.Exists(Path.Combine(outDir, "eula.txt")));
                Assert.IsTrue(File.ReadAllText(Path.Combine(outDir, "start.bat")).Contains("-Xmx6G"));
                Assert.AreEqual(1, summary.CopiedConfigCount);
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [TestMethod]
        public void OptionsTemplateCore_ExtractsAndMergesWithoutOverwritingInstanceKeys()
        {
            string sourceOptions = string.Join("\n", new[] {
                "fov:0.5",
                "lang:zh_cn",
                "key_key.jump:key.keyboard.space",
                "soundCategory_master:0.6",
                "resourcePacks:[\"vanilla\",\"packA\"]",
                "lastServer:play.example.com"
            });
            string tpl = OptionsTemplateCore.ExtractTemplateFromOptionsText(sourceOptions);
            Assert.IsTrue(tpl.Contains("fov:0.5"));
            Assert.IsTrue(tpl.Contains("key_key.jump:key.keyboard.space"));
            Assert.IsFalse(tpl.Contains("resourcePacks"));
            Assert.IsFalse(tpl.Contains("lastServer"));

            string targetOptions = string.Join("\n", new[] {
                "fov:0.0",
                "resourcePacks:[\"vanilla\",\"serverOnlyPack\"]",
                "lastServer:keep.me.net"
            });
            var merged = OptionsTemplateCore.MergeTemplateIntoOptionsText(targetOptions, tpl);
            Assert.AreEqual(4, merged.UpdatedCount);
            Assert.IsTrue(merged.MergedText.Contains("fov:0.5"));
            Assert.IsTrue(merged.MergedText.Contains("key_key.jump:key.keyboard.space"));
            Assert.IsTrue(merged.MergedText.Contains("lastServer:keep.me.net"));
            Assert.IsTrue(merged.MergedText.Contains("serverOnlyPack"));
        }

        [TestMethod]
        public void ModConfigEditorCore_ParsesAndSavesTomlWithBakBackup()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "pcllk_cfg_test_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                string cfgDir = Path.Combine(tempRoot, "config");
                Directory.CreateDirectory(cfgDir);
                string tomlPath = Path.Combine(cfgDir, "sample.toml");
                File.WriteAllText(tomlPath, "# Demo comment\n[general]\nenabled = true # inline\nmaxChunks = 16\ntitle = \"hello\"\n");

                var files = ModConfigEditorCore.ScanConfigFiles(tempRoot, "sample");
                Assert.AreEqual(1, files.Count);

                var entries = ModConfigEditorCore.ParseConfigEntries(tomlPath);
                Assert.AreEqual(3, entries.Count);
                Assert.AreEqual(ModConfigEditorCore.ConfigValueType.Boolean, entries[0].ValueType);
                Assert.AreEqual(ModConfigEditorCore.ConfigValueType.Number, entries[1].ValueType);

                entries[0].RawValue = "false";
                entries[1].RawValue = "32";
                int saved = ModConfigEditorCore.SaveConfigEntriesWithBackup(tomlPath, entries);
                Assert.AreEqual(2, saved);
                Assert.IsTrue(File.Exists(tomlPath + ".bak"));
                string newText = File.ReadAllText(tomlPath);
                Assert.IsTrue(newText.Contains("false"));
                Assert.IsTrue(newText.Contains("32"));

                Assert.IsTrue(ModConfigEditorCore.RestoreConfigBackup(tomlPath));
                Assert.IsTrue(File.ReadAllText(tomlPath).Contains("enabled = true"));
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [TestMethod]
        public void LwjglPatchCore_Patches3xAndRefuses2x()
        {
            string json3 = @"{
                ""id"": ""1.20.4"",
                ""libraries"": [
                    { ""name"": ""org.lwjgl:lwjgl:3.3.2"", ""downloads"": { ""artifact"": { ""path"": ""org/lwjgl/lwjgl/3.3.2/lwjgl-3.3.2.jar"", ""url"": ""https://libraries.minecraft.net/org/lwjgl/lwjgl/3.3.2/lwjgl-3.3.2.jar"", ""sha1"": ""abc"", ""size"": 100 } } },
                    { ""name"": ""com.google.guava:guava:32.1.2-jre"" }
                ]
            }";
            Assert.AreEqual("3.3.2", LwjglPatchCore.DetectLwjglVersion(json3));
            var patched = LwjglPatchCore.PatchLwjglVersionInJson(json3, "3.3.6");
            Assert.AreEqual("", patched.Warning);
            Assert.AreEqual(1, patched.ReplacedCount);
            Assert.AreEqual("3.3.6", LwjglPatchCore.DetectLwjglVersion(patched.PatchedJson));
            Assert.IsTrue(patched.PatchedJson.Contains("lwjgl-3.3.6.jar"));
            Assert.IsFalse(patched.PatchedJson.Contains("\"sha1\""));

            string json2 = @"{ ""libraries"": [ { ""name"": ""org.lwjgl.lwjgl:lwjgl:2.9.4-nightly-20150209"" } ] }";
            var blocked = LwjglPatchCore.PatchLwjglVersionInJson(json2, "3.3.3");
            Assert.AreEqual(0, blocked.ReplacedCount);
            Assert.IsTrue(blocked.Warning.Contains("2.x"));
        }

        [TestMethod]
        public void LauncherMigrationCore_RedactsTokensAndRoundTripsZip()
        {
            string tempRoot = Path.Combine(Path.GetTempPath(), "pcllk_mig_test_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                string srcData = Path.Combine(tempRoot, "src");
                string dstData = Path.Combine(tempRoot, "dst");
                string zipPath = Path.Combine(tempRoot, "out.pcllk-migrate.zip");
                Directory.CreateDirectory(srcData);

                File.WriteAllText(Path.Combine(srcData, "Global.ini"),
                    "CacheMsV2Access:SECRET_TOKEN_XYZ\nLoginAuthPresets:[]\nUiLauncherTheme:2\n");
                File.WriteAllText(Path.Combine(srcData, "Hotkeys.json"), "[{\"Action\":0}]");

                var exp = LauncherMigrationCore.ExportMigrationBundle(srcData, zipPath, false, "v1.2.0");
                Assert.AreEqual(1, exp.RedactedKeysCount);

                var imp = LauncherMigrationCore.ImportMigrationBundle(zipPath, dstData);
                Assert.AreEqual(2, imp.ImportedFilesCount);
                string dstIni = File.ReadAllText(Path.Combine(dstData, "Global.ini"));
                Assert.IsFalse(dstIni.Contains("SECRET_TOKEN_XYZ"));
                Assert.IsTrue(dstIni.Contains("UiLauncherTheme:2"));
                Assert.IsTrue(File.Exists(Path.Combine(dstData, "Hotkeys.json")));
            }
            finally
            {
                try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
            }
        }

        [TestMethod]
        public void WikiAndCommunityCore_ParsesPmcRssSafelyAndBlocksDtd()
        {
            string xml = @"<?xml version=""1.0"" encoding=""utf-8""?>
<rss version=""2.0"" xmlns:media=""http://search.yahoo.com/mrss/"">
  <channel>
    <item>
      <title>Medieval Castle Pack</title>
      <link>https://www.planetminecraft.com/project/medieval-castle-123456/</link>
      <description>&lt;p&gt;Cool castle map &amp;amp; interior&lt;/p&gt;</description>
      <media:thumbnail url=""https://static.planetminecraft.com/files/image/thumb.jpg"" />
    </item>
  </channel>
</rss>";
            var parsed = WikiAndCommunityCore.ParsePmcRssXml(xml);
            Assert.AreEqual(1, parsed.Count);
            Assert.AreEqual("Medieval Castle Pack", parsed[0].Title);
            Assert.IsTrue(parsed[0].ItemId.StartsWith("pmc:"));
            Assert.AreEqual("https://static.planetminecraft.com/files/image/thumb.jpg", parsed[0].ThumbnailUrl);

            string xxeXml = @"<!DOCTYPE foo [ <!ENTITY xxe SYSTEM ""file:///etc/passwd""> ]><rss><channel></channel></rss>";
            AssertThrows<System.Xml.XmlException>(() => WikiAndCommunityCore.ParsePmcRssXml(xxeXml));
        }

        [TestMethod]
        public void LiveLogCore_EncodesLargePayloadsBeyond65KbSafely()
        {
            string hugeLog = new string('A', 90000) + "\n[main/ERROR] Boom & crash!";
            string body = LiveLogCore.EncodeFormUrlBody("content", hugeLog);
            Assert.IsTrue(body.StartsWith("content=AAAA"));
            Assert.IsTrue(body.Contains("%26"));
            Assert.IsTrue(body.Length > 90000);
        }

        [TestMethod]
        public void McServerPingCore_ParsesSerializesServersAndStripsMotdColors()
        {
            var servers = new[]
            {
                new McServerPingCore.ServerConfigEntry { Name = "生存主服", Address = "play.example.com:25565" },
                new McServerPingCore.ServerConfigEntry { Name = "空白跳过", Address = "  " }
            };
            string json = McServerPingCore.SerializeServerConfigList(servers);
            var parsed = McServerPingCore.ParseServerConfigList(json);
            Assert.AreEqual(1, parsed.Count);
            Assert.AreEqual("生存主服", parsed[0].Name);
            Assert.AreEqual("play.example.com:25565", parsed[0].Address);
            Assert.AreEqual("Welcome Survival Server", McServerPingCore.StripMinecraftColorCodes("§a§lWelcome §r§6Survival Server"));
        }

        [TestMethod]
        public void ResourceSearchCache_EnforcesLruCapacityAndTtl()
        {
            ResourceSearchCache.Clear();
            var t0 = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc);
            ResourceSearchCache.Put("k1", "v1", MaxCapacity: 2, NowUtc: t0);
            ResourceSearchCache.Put("k2", "v2", MaxCapacity: 2, NowUtc: t0);
            string hit1 = null;
            Assert.IsTrue(ResourceSearchCache.TryGet("k1", ref hit1, TimeSpan.FromMinutes(3), t0));
            Assert.AreEqual("v1", hit1);

            // Adding k3 evicts least-recently-used k2 while keeping promoted k1
            ResourceSearchCache.Put("k3", "v3", MaxCapacity: 2, NowUtc: t0);
            string miss2 = null;
            Assert.IsFalse(ResourceSearchCache.TryGet("k2", ref miss2, TimeSpan.FromMinutes(3), t0));
            Assert.IsTrue(ResourceSearchCache.TryGet("k1", ref hit1, TimeSpan.FromMinutes(3), t0));

            // Expired after TTL
            Assert.IsFalse(ResourceSearchCache.TryGet("k1", ref hit1, TimeSpan.FromMinutes(3), t0.AddMinutes(5)));
            ResourceSearchCache.Clear();
        }
    }
}
