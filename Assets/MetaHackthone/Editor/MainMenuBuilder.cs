using System;
using System.IO;
using System.Linq;
using CloudGarden.Integration;
using PhysicalAssembly.MetaXR;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PhysicalAssembly.Editor
{
    public sealed class MainMenuBuilder : IPreprocessBuildWithReport
    {
        public const string ScenePath="Assets/MetaHackthone/Scenes/MainMenu.unity";
        const string Art="Assets/MetaHackthone/Generated/MainMenu";
        public int callbackOrder=>0;
        public void OnPreprocessBuild(BuildReport report)
        {
            if(report.summary.platform==BuildTarget.Android && PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)=="com.metahackathon2026.emberdeep")
            {
                var expected=new[]{"Assets/FireRescue/Scenes/EmberdeepCamp.unity","Assets/FireRescue/Scenes/EmberdeepFireground.unity"};
                if(!EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).SequenceEqual(expected))
                    throw new BuildFailedException("Emberdeep must contain only its fire camp and fireground scenes, in that order.");
                return;
            }
            if(EditorBuildSettings.scenes.FirstOrDefault(s=>s.enabled)?.path!=ScenePath)
                throw new BuildFailedException("MainMenu must be the first enabled build scene. Run MainMenuBuilder.Build() to make it.");
        }
        public static void EnsureFirstScene()
        {
            if(!File.Exists(ScenePath)) return;
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)}
                .Concat(EditorBuildSettings.scenes.Where(s=>s.path!=ScenePath)).ToArray();
        }
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            for(int i=0;i<SceneManager.sceneCount;i++) if(SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Directory.CreateDirectory(Art); AssetDatabase.Refresh();
                bool existing=File.Exists(ScenePath);
                var scene=existing ? EditorSceneManager.OpenScene(ScenePath) : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                var menu=existing ? scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MainMenuBootstrap>(true)).Single() : CreateMenu();
                var table=menu.CollectionPrefab ? menu.CollectionPrefab : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CrystalTable/CrystalTableMenu.prefab");
                bool placed=table && EnsureCollectionInstance(menu,table);
                if(!existing || placed) EditorSceneManager.SaveScene(scene,ScenePath);
                // Keep the authored fallback rig dormant until MetaHandInputAdapter resolves the shared player.
                var workshop=EditorSceneManager.OpenScene("Assets/MetaHackthone/Scenes/Workshop.unity",OpenSceneMode.Single);
                var input=workshop.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MetaHandInputAdapter>(true)).Single();
                input.XRRig.gameObject.SetActive(false); input.DesktopCamera.gameObject.SetActive(false);
                WorkshopBootstrap.ConfigureNavigationButtons(input.Workshop.Layout.transform);
                EditorSceneManager.SaveScene(workshop);
                EnsureFirstScene(); AssetDatabase.SaveAssets();
                Debug.Log("MAIN_MENU_ASSETS_READY");
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }
        static MainMenuBootstrap CreateMenu()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CloudGarden/Prefabs/MetaHackathonPlayer.prefab");
            if(!prefab) throw new InvalidOperationException("Shared player prefab is missing.");
            var menu=new GameObject("Main Menu").AddComponent<MainMenuBootstrap>(); menu.PlayerPrefab=prefab;
            menu.PanelMaterial=Material("Panel",new Color(.025f,.045f,.065f));
            menu.CardMaterial=Material("Card",new Color(.065f,.13f,.16f));
            menu.AccentMaterial=Material("Placement",new Color(.07f,.27f,.25f));
            var light=new GameObject("Menu light").AddComponent<Light>(); light.type=LightType.Directional; light.intensity=.8f;
            menu.MenuLight=light;
            light.transform.rotation=Quaternion.Euler(45,-30,0); light.shadows=LightShadows.None;
            RenderSettings.fog=false;
            return menu;
        }
        public static bool EnsureCollectionInstance(MainMenuBootstrap menu,GameObject prefab)
        {
            if(menu.SceneCollection && menu.CollectionPrefab==prefab && menu.CollectionAnchor && menu.ScenePlayer) return false;
            if(!menu.SceneCollection)
            {
                var instance=menu.transform.Cast<Transform>().FirstOrDefault(child=>PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject)==prefab);
                if(!instance) instance=((GameObject)PrefabUtility.InstantiatePrefab(prefab,menu.transform)).transform;
                menu.SceneCollection=instance;
            }
            if(!menu.CollectionAnchor)
            {
                var anchor=new GameObject("Collection menu root").transform;
                anchor.SetParent(menu.transform,false);
                anchor.localPosition=new Vector3(0,1.6f-MainMenuBootstrap.CollectionBelowEye,MainMenuBootstrap.CollectionDistance);
                menu.SceneCollection.SetParent(anchor,false);
                menu.CollectionAnchor=anchor;
            }
            if(!menu.ScenePlayer)
            {
                menu.ScenePlayer=(GameObject)PrefabUtility.InstantiatePrefab(menu.PlayerPrefab,menu.gameObject.scene);
                var rig=menu.ScenePlayer.GetComponentInChildren<MetaPlayerRig>(true);
                rig.XRRig.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(rig.XRRig.gameObject);
                var camera=rig.DesktopCamera;
                var eye=menu.transform.TransformPoint(new Vector3(0,1.6f,0));
                var target=menu.SceneCollection.position+menu.transform.up*.08f;
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye,menu.transform.up));
                camera.fieldOfView=55;
                camera.backgroundColor=new Color(.018f,.028f,.044f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(camera.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
            }
            menu.CollectionPrefab=prefab;
            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            return true;
        }
        static Material Material(string name,Color color)
        {
            var path=Art+"/"+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material)
            {
                var shader=Shader.Find("Universal Render Pipeline/Unlit");
                if(!shader) throw new InvalidOperationException("URP Unlit shader is missing.");
                material=new Material(shader); AssetDatabase.CreateAsset(material,path);
            }
            material.color=color; EditorUtility.SetDirty(material); return material;
        }
    }
}
