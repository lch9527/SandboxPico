using System.IO;
using System.Linq;
using NUnit.Framework;
using PhysicalAssembly.Editor;
using UnityEditor;
using UnityEngine;

namespace PhysicalAssembly.Tests
{
    public sealed class BuildAndRunTests
    {
        [Test] public void ParsesTheAdbDeviceList()
        {
            var devices=Headsets.ParseDevices("* daemon not running; starting now at tcp:5037\r\n* daemon started successfully\r\nList of devices attached\r\n"+
                "PA94Y0MGL6240169G\tdevice\r\n1WMHHA66GN2046\tunauthorized\r\n2G0YC5ZG7M00PB\toffline\r\n\r\n");
            CollectionAssert.AreEqual(new[] { ("PA94Y0MGL6240169G","device"),("1WMHHA66GN2046","unauthorized"),("2G0YC5ZG7M00PB","offline") },devices);
            Assert.IsEmpty(Headsets.ParseDevices("List of devices attached\n\n"));
        }
        [Test] public void TellsQuestFromPico()
        {
            Assert.AreEqual((DevicePlatform?)DevicePlatform.Quest,Headsets.Classify("Oculus\r","Quest 2\r").platform);
            Assert.AreEqual("Quest 2",Headsets.Classify("Oculus","Quest 2").name);
            Assert.AreEqual("Quest 3",Headsets.Classify("Meta","Quest 3").name);
            Assert.AreEqual(((DevicePlatform?)DevicePlatform.Pico,"PICO 4 Ultra"),Headsets.Classify("Pico","A9210"));
            Assert.IsNull(Headsets.Classify("samsung","SM-S918B").platform);
        }
        [Test] public void NamesApksPerPlatform()
        {
            Assert.AreEqual("Builds/ShapeOfMemory.apk",BuildRunner.ApkPath("ShapeOfMemory",DevicePlatform.Quest));
            Assert.AreEqual("Builds/ShapeOfMemory-Pico.apk",BuildRunner.ApkPath("ShapeOfMemory",DevicePlatform.Pico));
            // Outside a BuildRunner build, PicoBuild's hooks only have the file name to go by.
            Assert.IsTrue(BuildRunner.IsPico("D:/x/Builds/MetaHackthone-Pico.apk"));
            Assert.IsFalse(BuildRunner.IsPico("D:/x/Builds/MetaHackthone.apk"));
        }
        [Test] public void InstallErrorsComeWithAdvice()
        {
            StringAssert.Contains("another computer",Headsets.Advice("Failure [INSTALL_FAILED_UPDATE_INCOMPATIBLE: Existing package signatures do not match]"));
            StringAssert.Contains("system library",Headsets.Advice("Failure [INSTALL_FAILED_MISSING_SHARED_LIBRARY: Supplement horizonos-supplement-hzplatformclientcore does not exist]"));
            Assert.IsNull(Headsets.Advice("Failure [INSTALL_FAILED_SOMETHING_NEW]"));
        }
        [Test] public void ConfigsBuildRealScenesToDistinctApks()
        {
            var configs=DeployConfig.All();
            // Titles name the games in the window; package ids keep each game's install (and saves) apart on a headset.
            CollectionAssert.AllItemsAreUnique(configs.Select(c=>c.Title));
            CollectionAssert.AllItemsAreUnique(configs.Select(c=>c.Package));
            foreach(var config in configs)
            {
                Assert.IsTrue(config.Quest || config.Pico,config.name+" builds for no platform");
                Assert.IsNotEmpty(config.ScenePaths,config.name+" has no scenes");
                foreach(var scene in config.ScenePaths) FileAssert.Exists(scene,config.name);
            }
            var apks=configs.SelectMany(c=>new[] { DevicePlatform.Quest,DevicePlatform.Pico }.Where(c.Supports).Select(c.ApkPath)).ToArray();
            CollectionAssert.AllItemsAreUnique(apks);
        }
        // Sandbox copy: the menu + workbench app comes first (the project's build list), and SnapCar can still be built alone.
        [Test] public void SandboxComesFirstAndSnapCarBuildsAlone()
        {
            var all=DeployConfig.All().First();
            Assert.AreSame(all,DeployConfig.Find("MetaHackathon2026"),"found by its asset name too (BuildRunner's command line)");
            Assert.AreEqual("Assets/MetaHackthone/Scenes/MainMenu.unity",all.ScenePaths.First());
            CollectionAssert.AreEqual(EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path),all.ScenePaths);
            Assert.AreEqual(PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android),all.Package,"the project's own id");
            var snap=DeployConfig.Find("SnapCar");
            Assert.IsNotNull(snap,"SnapCar config");
            CollectionAssert.AreEqual(new[] { "Assets/MetaHackthone/Scenes/DownhillSandbox.unity" },snap.ScenePaths);
            Assert.AreEqual("com.metahackathon2026.snapcar",snap.Package); Assert.AreEqual("Builds/SnapCar-Pico.apk",snap.ApkPath(DevicePlatform.Pico));
        }
        [Test] public void ThePickedPlatformIsUsedUnlessTheGameLacksIt()
        {
            var config=ScriptableObject.CreateInstance<DeployConfig>();
            var before=BuildAndRun.Platform;
            try
            {
                BuildAndRun.Platform=DevicePlatform.Pico;
                Assert.AreEqual(DevicePlatform.Pico,BuildAndRun.PlatformFor(config,null));
                config.Pico=false;
                Assert.AreEqual(DevicePlatform.Quest,BuildAndRun.PlatformFor(config,null),"a Quest-only game builds for Quest");
                Assert.AreEqual("Meta Quest",DevicePlatform.Quest.Label()); Assert.AreEqual("PICO",DevicePlatform.Pico.Label());
            }
            finally { BuildAndRun.Platform=before; Object.DestroyImmediate(config); }
        }
        // The menu bar's own root is spelled MetaHackathon; nothing is left under the old spelling.
        [Test] public void NoMenuUnderTheOldSpelling()
        {
            var old=TypeCache.GetMethodsWithAttribute<MenuItem>().SelectMany(m=>m.GetCustomAttributes(typeof(MenuItem),false).Cast<MenuItem>())
                .Select(a=>a.menuItem).Where(p=>p.StartsWith("MetaHackthone/")).ToArray();
            CollectionAssert.IsEmpty(old);
        }
        [Test] public void BuildIconSwapsInAndBackOut()
        {
            string before=BuildRunner.DefaultIconPath();
            var icon=DeployConfig.Find("MetaHackathon2026").Icon;
            try
            {
                BuildRunner.SetDefaultIcon(icon);
                Assert.AreEqual(AssetDatabase.GetAssetPath(icon),BuildRunner.DefaultIconPath());
            }
            finally { BuildRunner.SetDefaultIcon(before==""?null:AssetDatabase.LoadAssetAtPath<Texture2D>(before)); }
            Assert.AreEqual(before,BuildRunner.DefaultIconPath());
        }
        [Test] public void LaunchArgumentsComeFromOverridesInTheEditor()
        {
            try
            {
                Assert.IsNull(LaunchArguments.Get("level"));
                LaunchArguments.Overrides["level"]="BonVoyage"; Assert.AreEqual("BonVoyage",LaunchArguments.Get("level"));
            }
            finally { LaunchArguments.Overrides.Clear(); }
        }
        // An APK is stale when it's missing, when game code recompiled after it, or when the level or what it uses changed.
        [Test] public void StaleBuildsAreNoticed()
        {
            var config=ScriptableObject.CreateInstance<DeployConfig>();
            config.ApkName="StaleTest"; config.LevelFolder="Assets/MetaHackthone/Levels";
            string apk=config.ApkPath(DevicePlatform.Quest);
            try
            {
                StringAssert.Contains("no StaleTest.apk",BuildRunner.Stale(config,DevicePlatform.Quest,""));
                Directory.CreateDirectory("Builds"); File.WriteAllText(apk,"");
                Assert.IsNull(BuildRunner.Stale(config,DevicePlatform.Quest,"GravityGarage25D_Default"),"newer than everything");
                StringAssert.Contains("doesn't exist",BuildRunner.Stale(config,DevicePlatform.Quest,"NoSuchLevel"));
                File.SetLastWriteTime(apk,new System.DateTime(2001,1,1));
                StringAssert.Contains("code changed",BuildRunner.Stale(config,DevicePlatform.Quest,"GravityGarage25D_Default"));
            }
            finally { File.Delete(apk); Object.DestroyImmediate(config); }
        }
    }
}
