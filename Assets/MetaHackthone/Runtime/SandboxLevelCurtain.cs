using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace PhysicalAssembly
{
    // Next Level transition. Copies of the level's own cloud puffs roll in from both sides and close around the
    // player, a cloud-coloured fill shuts out everything behind them, the level is swapped while none of it can be
    // seen, a banner names the new level, then the clouds part again. Nothing ever pops in view.
    // Everything lives under one root that follows the head, so stopping early only has to destroy that root.
    public sealed class SandboxLevelCurtain : MonoBehaviour
    {
        public const float CloseSeconds=1f, HoldSeconds=1.1f, OpenSeconds=1.1f;
        public static bool Playing { get; private set; }
        // Test fixtures set this so that Next Level switches at once.
        public static bool Suppressed;
        public static SandboxLevelCurtain Current { get; private set; }
        public bool Covered { get; private set; }
        public bool Swapped { get; private set; }

        // Each bank is a jittered grid of puffs spanning one side of the view; closed, the two banks overlap at the centre.
        const int BankColumns=4, BankRows=4;
        const float BankSpan=112, BankOpenYaw=100, PuffNear=1.0f, PuffFar=1.6f;
        // Render order: the fill covers the whole level and its UI, the puffs draw over the fill, the banner over both.
        const int FillQueue=3050, PuffQueue=3100, BannerQueue=3200;
        static readonly Color Sky=new(.96f,.97f,1f), Haze=new(.86f,.89f,1f), Under=new(.70f,.75f,.98f);
        static readonly Color BannerBlue=new(.10f,.23f,.69f), BannerSub=new(.75f,.82f,1f), PipDone=new(1f,.78f,.16f), PipLocked=new(.47f,.53f,.67f);

        DownhillController level; Camera view; Func<bool> swap;
        Shader shader; SandboxCourseId next;
        Transform root, left, right, banner;
        Material fill;
        readonly List<(Material material,Color color)> bannerLooks=new();
        readonly List<Object> owned=new();
        bool xr; float yaw;

        public static bool TryPlay(DownhillController level,SandboxCourseId next,Func<bool> swap)
        {
            if(Suppressed || Playing || !Application.isPlaying || !level || swap==null) return false;
            var camera=Camera.main; var shader=Resources.Load<Shader>("SandboxCurtain");
            if(!camera || !shader) return false;
            var curtain=new GameObject("Next level curtain").AddComponent<SandboxLevelCurtain>();
            if(curtain.gameObject.scene!=level.gameObject.scene) SceneManager.MoveGameObjectToScene(curtain.gameObject,level.gameObject.scene);
            curtain.level=level; curtain.view=camera; curtain.shader=shader; curtain.next=next; curtain.swap=swap;
            Playing=true; Current=curtain; curtain.StartCoroutine(curtain.Run()); return true;
        }

        IEnumerator Run()
        {
            Build();
            float clock=0;
            Sound(SandboxSoundCue.Travel);
            while(clock<CloseSeconds) { Close(clock/CloseSeconds); yield return null; clock+=Step(); }
            Close(1); Covered=true;
            yield return null; // one fully covered frame reaches the screen before the old level goes
            try { Swapped=swap(); } catch(Exception error) { Debug.LogException(error); }
            if(Swapped) { ShowBanner(); Sound(SandboxSoundCue.Reveal); }
            for(clock=0;clock<HoldSeconds;clock+=Step()) { Hold(clock); yield return null; }
            Covered=false; Sound(SandboxSoundCue.Travel);
            for(clock=0;clock<OpenSeconds;clock+=Step()) { Open(clock/OpenSeconds); yield return null; }
            Destroy(gameObject);
        }
        // The curtain's own clock: unscaled, and clamped so the hitch of building the new level cannot skip the hold.
        static float Step() => Mathf.Min(Time.unscaledDeltaTime,.05f);
        static float Smooth(float t) { t=Mathf.Clamp01(t); return t*t*(3-2*t); }

        void Close(float t)
        {
            Slide(Smooth(t));
            SetAlpha(fill,Color.white,Smooth((t-.4f)/.6f));
        }
        void Hold(float t)
        {
            if(!banner) return;
            // The banner pops in, overshooting a little, as the new level settles behind the clouds.
            float pop=Mathf.Clamp01(t/.35f), back=pop-1, overshoot=1+2.7f*back*back*back+1.7f*back*back; // ease-out-back
            banner.localScale=Vector3.one*BannerScale*Mathf.LerpUnclamped(.82f,1f,overshoot); BannerAlpha(Smooth(pop*1.6f));
        }
        void Open(float t)
        {
            Slide(1-Smooth(t));
            SetAlpha(fill,Color.white,1-Smooth(t/.5f));
            if(!banner) return;
            float lift=Smooth((t-.2f)/.65f);
            banner.localPosition=bannerHome+Vector3.up*(.12f*lift); BannerAlpha(1-lift);
        }
        void Slide(float closed)
        {
            float offset=(1-closed)*BankOpenYaw;
            left.localRotation=Quaternion.Euler(0,-offset,0); right.localRotation=Quaternion.Euler(0,offset,0);
        }
        void LateUpdate()
        {
            if(!root || !view) return;
            root.position=view.transform.position;
            // In a headset the curtain stays put while the head turns; a desktop view is carried along with the camera.
            if(!xr) root.rotation=Quaternion.Euler(0,Yaw(view.transform),0);
        }
        void OnDestroy()
        {
            foreach(var item in owned) if(item) Destroy(item);
            owned.Clear();
            if(Current==this) { Current=null; Playing=false; }
        }

        static float Yaw(Transform t)
        {
            var forward=Vector3.ProjectOnPlane(t.forward,Vector3.up);
            return forward.sqrMagnitude<.0001f?t.eulerAngles.y:Quaternion.LookRotation(forward,Vector3.up).eulerAngles.y;
        }

        void Build()
        {
            xr=view.stereoEnabled; yaw=Yaw(view.transform);
            float down=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(view.transform.forward.y,-1,1))*Mathf.Rad2Deg,-10,35);
            bannerTilt=Quaternion.Euler(down,0,0); bannerHome=bannerTilt*Vector3.forward*BannerDistance;
            root=new GameObject("Curtain").transform; root.SetParent(transform,false);
            root.SetPositionAndRotation(view.transform.position,Quaternion.Euler(0,yaw,0));
            // The fill: a sphere around the head, white above and periwinkle below like the puffs, drawn over the level.
            fill=Own(new Material(shader) {name="Curtain fill",renderQueue=FillQueue});
            Shape("Cloud fill",SkyDome(2.5f),fill,root);
            SetAlpha(fill,Color.white,0);
            var looks=CloudLooks(level);
            left=Bank("Left clouds",-1,looks); right=Bank("Right clouds",1,looks);
            Slide(0);
        }

        // The level's own cloud puffs (mesh and body material), whitest first. Copies draw over the fill.
        List<(Mesh mesh,Material material)> CloudLooks(DownhillController owner)
        {
            var found=new List<(Mesh mesh,Material material)>();
            var scope=owner.Workshop && owner.Workshop.Layout?owner.Workshop.Layout.transform:owner.transform;
            foreach(var renderer in scope.GetComponentsInChildren<MeshRenderer>(true)) {
                if(!renderer.name.StartsWith("Cloud puff ")) continue;
                var filter=renderer.GetComponent<MeshFilter>(); var materials=renderer.sharedMaterials;
                if(!filter || !filter.sharedMesh || materials.Length==0 || !materials[0]) continue;
                if(found.Exists(f=>f.mesh==filter.sharedMesh && f.material==materials[0])) continue;
                found.Add((filter.sharedMesh,materials[0]));
            }
            // Material names end in their depth tier: higher numbers are the near, whitest clouds.
            found.Sort((a,b)=>string.CompareOrdinal(b.material.name,a.material.name));
            if(found.Count>6) found.RemoveRange(6,found.Count-6);
            var copies=new Dictionary<Material,Material>();
            for(int i=0;i<found.Count;i++) {
                if(!copies.TryGetValue(found[i].material,out var copy)) {
                    copy=Own(new Material(found[i].material) {name=found[i].material.name+" (curtain)",renderQueue=PuffQueue});
                    copies.Add(found[i].material,copy);
                }
                found[i]=(found[i].mesh,copy);
            }
            return found;
        }
        Transform Bank(string name,int side,List<(Mesh mesh,Material material)> looks)
        {
            var bank=new GameObject(name).transform; bank.SetParent(root,false);
            if(looks.Count==0) return bank; // no clouds in this level: the fill alone covers the switch
            var random=new System.Random(side<0?4127:9311);
            float R() => (float)random.NextDouble();
            for(int i=0;i<BankColumns*BankRows;i++) {
                int column=i%BankColumns, row=i/BankColumns;
                float across=side*Mathf.Lerp(4,BankSpan,(column+R()*.85f)/BankColumns);
                float elevation=Mathf.Lerp(-50,54,(row+R()*.85f)/BankRows);
                float distance=Mathf.Lerp(PuffNear,PuffFar,R());
                var look=looks[(i+(side<0?0:3))%looks.Count];
                var puff=Shape("Cloud puff",look.mesh,look.material,bank);
                puff.localPosition=Quaternion.Euler(-elevation,across,0)*Vector3.forward*distance;
                puff.localRotation=Quaternion.Euler(0,across+180+Mathf.Lerp(-30,30,R()),0);
                // Farther puffs are larger, so every puff fills about the same part of the view.
                puff.localScale=Vector3.one*distance*Mathf.Lerp(.8f,1.15f,R());
            }
            return bank;
        }

        // The banner hangs where the player is looking when they press Next Level (they usually look down at the
        // workbench), kept between 35 degrees down and 10 up so it never ends up underfoot or overhead.
        const float BannerDistance=1.15f, BannerScale=1.2f;
        Vector3 bannerHome; Quaternion bannerTilt;
        void ShowBanner()
        {
            banner=new GameObject("Level banner").transform; banner.SetParent(root,false);
            banner.localPosition=bannerHome; banner.localRotation=bannerTilt; banner.localScale=Vector3.one*BannerScale*.82f;
            Look("Shadow",Rounded(.57f,.18f,.03f),new Color(0,0,0,.28f),BannerQueue,new Vector3(.008f,-.012f,.004f));
            Look("Panel",Rounded(.56f,.17f,.028f),BannerBlue,BannerQueue+1,Vector3.zero);
            Look("Trim",RoundedRing(.535f,.145f,.018f,.004f),new Color(1,1,1,.38f),BannerQueue+2,Vector3.zero);
            int number=SandboxCourseCatalog.Number(next), count=SandboxCourseCatalog.Courses.Count;
            Label("Level number","LEVEL "+number+" OF "+count,.024f,FontStyle.Bold,BannerSub,new Vector3(0,.042f,0));
            Label("Level title",SandboxCourseCatalog.Title(next).ToUpperInvariant(),.052f,FontStyle.Bold,Color.white,new Vector3(0,-.02f,0));
            // Progress: finished levels gold, this one white, the rest locked.
            var disc=Disc(.011f);
            for(int i=0;i<count;i++)
                Look("Progress "+(i+1),disc,i<number-1?PipDone:i==number-1?Color.white:PipLocked,BannerQueue+2,new Vector3((i-(count-1)*.5f)*.034f,-.125f,0));
            BannerAlpha(0);
        }
        void Look(string name,Mesh mesh,Color color,int queue,Vector3 position)
        {
            var material=Own(new Material(shader) {name="Banner "+name,renderQueue=queue});
            Shape(name,mesh,material,banner).localPosition=position;
            bannerLooks.Add((material,color));
        }
        void Label(string name,string text,float height,FontStyle style,Color color,Vector3 position)
        {
            var t=new GameObject(name).transform; t.SetParent(banner,false); t.localPosition=position;
            var label=t.gameObject.AddComponent<TextMesh>(); label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize=64; label.fontStyle=style; label.characterSize=height*10/64;
            label.anchor=TextAnchor.MiddleCenter; label.alignment=TextAlignment.Center; label.color=Color.white; label.text=text;
            label.font.RequestCharactersInTexture(text,64,style);
            // Glyphs come from the font texture; the curtain shader keeps them on top of the clouds.
            var material=Own(new Material(shader) {name="Banner "+name,renderQueue=BannerQueue+3,mainTexture=label.font.material.mainTexture});
            material.SetFloat("_AlphaOnly",1);
            t.GetComponent<MeshRenderer>().sharedMaterial=material;
            bannerLooks.Add((material,color));
        }
        void BannerAlpha(float alpha)
        {
            foreach(var (material,color) in bannerLooks) SetAlpha(material,color,alpha);
        }
        static void SetAlpha(Material material,Color color,float alpha)
        {
            if(!material) return;
            color.a*=Mathf.Clamp01(alpha); material.SetColor("_Color",color);
        }
        void Sound(SandboxSoundCue cue)
        {
            if(level && level.Audio && view) level.Audio.Play(cue,view.transform.position+view.transform.forward*.6f);
        }

        T Own<T>(T item) where T:Object { owned.Add(item); return item; }
        Transform Shape(string name,Mesh mesh,Material material,Transform parent)
        {
            var go=new GameObject(name); go.transform.SetParent(parent,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.Off; renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return go.transform;
        }

        Mesh SkyDome(float radius)
        {
            const int around=32, up=16;
            var vertices=new List<Vector3>(); var colors=new List<Color>(); var triangles=new List<int>();
            for(int j=0;j<=up;j++) {
                float v=j/(float)up, angle=Mathf.Lerp(-90,90,v)*Mathf.Deg2Rad, y=Mathf.Sin(angle), ring=Mathf.Cos(angle);
                var color=y>0?Color.Lerp(Haze,Sky,y):Color.Lerp(Haze,Under,-y);
                for(int i=0;i<=around;i++) {
                    float a=i/(float)around*Mathf.PI*2;
                    vertices.Add(new Vector3(Mathf.Cos(a)*ring,y,Mathf.Sin(a)*ring)*radius); colors.Add(color);
                }
            }
            for(int j=0;j<up;j++) for(int i=0;i<around;i++) {
                int a=j*(around+1)+i, b=a+around+1;
                triangles.AddRange(new[]{a,b,a+1,a+1,b,b+1});
            }
            var mesh=Own(new Mesh {name="Curtain fill"}); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0);
            mesh.RecalculateBounds(); return mesh;
        }
        static List<Vector2> Outline(float width,float height,float radius)
        {
            const int segments=6; var points=new List<Vector2>();
            radius=Mathf.Min(radius,Mathf.Min(width,height)*.5f);
            for(int corner=0;corner<4;corner++) {
                var center=new Vector2((corner==0||corner==3?1:-1)*(width*.5f-radius),(corner<2?1:-1)*(height*.5f-radius));
                for(int j=0;j<=segments;j++) {
                    float angle=(corner*90+j*90f/segments)*Mathf.Deg2Rad;
                    points.Add(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius);
                }
            }
            return points;
        }
        Mesh Rounded(float width,float height,float radius)
        {
            var points=Outline(width,height,radius); var vertices=new List<Vector3>{Vector3.zero}; var triangles=new List<int>();
            foreach(var p in points) vertices.Add(p);
            for(int i=0;i<points.Count;i++) triangles.AddRange(new[]{0,1+(i+1)%points.Count,1+i});
            return Finish("Banner panel",vertices,triangles);
        }
        Mesh RoundedRing(float width,float height,float radius,float thickness)
        {
            var outer=Outline(width,height,radius); var inner=Outline(width-thickness*2,height-thickness*2,radius-thickness);
            var vertices=new List<Vector3>(); var triangles=new List<int>(); int n=outer.Count;
            foreach(var p in outer) vertices.Add(p);
            foreach(var p in inner) vertices.Add(p);
            for(int i=0;i<n;i++) { int a=i,b=(i+1)%n; triangles.AddRange(new[]{a,b,n+a,b,n+b,n+a}); }
            return Finish("Banner trim",vertices,triangles);
        }
        Mesh Disc(float radius)
        {
            const int segments=20; var vertices=new List<Vector3>{Vector3.zero}; var triangles=new List<int>();
            for(int i=0;i<segments;i++) { float a=i*Mathf.PI*2/segments; vertices.Add(new Vector3(Mathf.Cos(a),Mathf.Sin(a))*radius); }
            for(int i=0;i<segments;i++) triangles.AddRange(new[]{0,1+(i+1)%segments,1+i});
            return Finish("Banner pip",vertices,triangles);
        }
        Mesh Finish(string name,List<Vector3> vertices,List<int> triangles)
        {
            var mesh=Own(new Mesh {name=name}); mesh.SetVertices(vertices); mesh.SetTriangles(triangles,0);
            var white=new Color[vertices.Count]; for(int i=0;i<white.Length;i++) white[i]=Color.white; mesh.colors=white;
            mesh.RecalculateBounds(); return mesh;
        }
    }
}
