using System.Linq;
using CloudGarden.Integration;
using NUnit.Framework;
using PhysicalAssembly.Editor;
using PhysicalAssembly.MetaXR;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PhysicalAssembly.Tests
{
    // A PICO build must not start the main menu on its authored Meta player: without OVRPlugin its OVRManager fails and
    // the PICO shows one frozen, head-locked frame (2026-12-06).
    public sealed class PicoMenuPlayerTests
    {
        const string MetaPlayer="Assets/CloudGarden/Prefabs/MetaHackathonPlayer.prefab";
        const string PicoPlayer="Assets/MetaHackthone/Generated/PicoPlayer.prefab";
        readonly System.Collections.Generic.List<GameObject> created=new();

        [TearDown] public void Clean() { foreach(var go in created) if(go) Object.DestroyImmediate(go); created.Clear(); }

        static bool HasMetaRig(GameObject player)=>player.GetComponentsInChildren<Component>(true)
            .Any(c=>c && (c.GetType().Name=="OVRCameraRig" || c.GetType().Name=="OVRManager"));

        [Test] public void PicoBuildPutsThePicoPlayerInTheMenusPlace()
        {
            var meta=AssetDatabase.LoadAssetAtPath<GameObject>(MetaPlayer);
            var pico=AssetDatabase.LoadAssetAtPath<GameObject>(PicoPlayer);
            if(!pico) Assert.Ignore("No generated PICO player yet: it is made by the first PICO build.");
            Assert.IsNotNull(meta,MetaPlayer);
            var menu=new GameObject("Main Menu").AddComponent<MainMenuBootstrap>(); created.Add(menu.gameObject);
            var authored=(GameObject)PrefabUtility.InstantiatePrefab(meta,SceneManager.GetActiveScene());
            authored.transform.SetPositionAndRotation(new Vector3(1,0,2),Quaternion.Euler(0,90,0));
            var authoredRig=authored.GetComponentInChildren<MetaPlayerRig>(true);
            authoredRig.DesktopCamera.transform.SetPositionAndRotation(new Vector3(0,1.4f,-1),Quaternion.Euler(10,20,0));
            authoredRig.DesktopCamera.fieldOfView=47;
            menu.ScenePlayer=authored;
            Assert.IsTrue(HasMetaRig(authored),"the authored menu player is Meta's");

            created.Add(authored);
            PicoBuild.ReplaceScenePlayer(menu,pico);
            created.Add(menu.ScenePlayer);

            Assert.IsTrue(authored==null,"the Meta player is gone from the build's scene");
            Assert.AreSame(pico,PrefabUtility.GetCorrespondingObjectFromSource(menu.ScenePlayer));
            Assert.IsFalse(HasMetaRig(menu.ScenePlayer),"no OVR rig in a PICO menu");
            Assert.Less(Vector3.Distance(new Vector3(1,0,2),menu.ScenePlayer.transform.position),.001f,"at the authored player's place");
            var rig=menu.ScenePlayer.GetComponentInChildren<MetaPlayerRig>(true);
            Assert.IsNotNull(rig,"MainMenuBootstrap finds the PICO player's MetaPlayerRig");
            Assert.Less(Vector3.Distance(new Vector3(0,1.4f,-1),rig.DesktopCamera.transform.position),.001f,"the authored desktop view stays");
            Assert.AreEqual(47,rig.DesktopCamera.fieldOfView,.001f);

            var again=menu.ScenePlayer;
            PicoBuild.ReplaceScenePlayer(menu,pico);
            Assert.AreSame(again,menu.ScenePlayer,"a PICO player is left alone");
        }
    }
}
