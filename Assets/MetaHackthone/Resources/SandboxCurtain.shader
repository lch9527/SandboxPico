// Next Level cloud curtain: the cloud fill around the head and the level banner.
// Always drawn on top of the level (ZTest Always), tinted by vertex colour and _Color.
// _AlphaOnly 1 reads only the texture's alpha, for TextMesh glyphs from a font texture.
Shader "PhysicalAssembly/SandboxCurtain" {
Properties {
    _MainTex("Texture",2D)="white"{}
    _Color("Color",Color)=(1,1,1,1)
    _AlphaOnly("Alpha only (font)",Float)=0
}
SubShader { Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent" "IgnoreProjector"="True" } Pass {
Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma multi_compile_instancing
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
CBUFFER_START(UnityPerMaterial)
float4 _MainTex_ST; half4 _Color; half _AlphaOnly;
CBUFFER_END
struct A {float4 positionOS:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
struct V {float4 positionCS:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
V vert(A a){V o; UNITY_SETUP_INSTANCE_ID(a); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.positionCS=TransformObjectToHClip(a.positionOS.xyz); o.color=a.color*_Color; o.uv=TRANSFORM_TEX(a.uv,_MainTex); return o;}
half4 frag(V i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half4 t=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
    half4 c=i.color; c.rgb*=lerp(t.rgb,half3(1,1,1),_AlphaOnly); c.a*=t.a; return c;
}
ENDHLSL
} }
}
