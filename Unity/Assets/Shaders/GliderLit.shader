Shader "ATTHangGlider/Lit" {
Properties { _Glow("Lamp glow only",Range(0,3))=0  _MainTex("Texture",2D)="white"{} _Color("Tint",Color)=(1,1,1,1) _Cutoff("Cutoff",Range(0,1))=0 _UseAtlas("Atlas",Float)=1 _UseVertexColor("Vertex color",Float)=0 }
SubShader { Tags {"RenderType"="Opaque"} Cull Back
Pass { Tags {"LightMode"="ForwardBase"}
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#pragma target 3.5
#pragma multi_compile __ HANG_GLIDER_STEREO HANG_GLIDER_MULTIVIEW
#pragma multi_compile _ STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
#pragma multi_compile_instancing
#pragma multi_compile_fwdbase
#include "GliderStereo.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"
float4 _HangGliderAmbient;float _HangGliderAmbientActive;
sampler2D _MainTex;float4 _MainTex_ST;fixed4 _Color;float _Cutoff,_UseAtlas,_UseVertexColor,_Glow;
struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float4 atlas:TEXCOORD3;fixed4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 atlas:TEXCOORD1;float3 normal:TEXCOORD2;fixed4 color:COLOR;float3 worldPos:TEXCOORD4;SHADOW_COORDS(5) float3 vertexLights:TEXCOORD6; UNITY_VERTEX_OUTPUT_STEREO};
v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.atlas=v.atlas;o.color=v.color;o.normal=UnityObjectToWorldNormal(v.normal);o.worldPos=mul(unity_ObjectToWorld,v.vertex).xyz;o.vertexLights=0;
#ifdef VERTEXLIGHT_ON
o.vertexLights=Shade4PointLights(unity_4LightPosX0,unity_4LightPosY0,unity_4LightPosZ0,unity_LightColor[0].rgb,unity_LightColor[1].rgb,unity_LightColor[2].rgb,unity_LightColor[3].rgb,unity_4LightAtten0,o.worldPos,normalize(o.normal));
#endif
TRANSFER_SHADOW(o);return o;}
fixed4 frag(v2f i):SV_Target {UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float2 uv=i.uv;if(_UseAtlas>.5&&i.atlas.z>0&&i.atlas.w>0)uv=i.atlas.xy+frac(uv)*i.atlas.zw;fixed4 c=tex2D(_MainTex,uv)*_Color*lerp(fixed4(1,1,1,1),i.color,_UseVertexColor);clip(c.a-_Cutoff);float3 n=normalize(i.normal);UNITY_LIGHT_ATTENUATION(atten,i,i.worldPos);float3 ambient=_HangGliderAmbientActive>.5?_HangGliderAmbient.rgb:UNITY_LIGHTMODEL_AMBIENT.rgb*.5;float3 lighting=max(ambient,0)+i.vertexLights+_LightColor0.rgb*saturate(dot(n,normalize(UnityWorldSpaceLightDir(i.worldPos))))*atten;return fixed4(c.rgb*(lighting+_Glow),1);}
ENDHLSL
}
Pass { Tags {"LightMode"="ForwardAdd"} Blend One One ZWrite Off
HLSLPROGRAM
#pragma vertex vertAdd
#pragma fragment fragAdd
#pragma target 3.5
#pragma multi_compile __ HANG_GLIDER_STEREO HANG_GLIDER_MULTIVIEW
#pragma multi_compile _ STEREO_INSTANCING_ON STEREO_MULTIVIEW_ON
#pragma multi_compile_instancing
#pragma multi_compile_fwdadd_fullshadows
#include "GliderStereo.cginc"
#include "Lighting.cginc"
#include "AutoLight.cginc"
sampler2D _MainTex;float4 _MainTex_ST;fixed4 _Color;float _Cutoff,_UseAtlas,_UseVertexColor,_Glow;
struct appdataAdd {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float4 atlas:TEXCOORD3;fixed4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
struct v2fAdd {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 atlas:TEXCOORD1;float3 normal:TEXCOORD2;fixed4 color:COLOR;float3 worldPos:TEXCOORD4;LIGHTING_COORDS(5,6) UNITY_VERTEX_OUTPUT_STEREO};
v2fAdd vertAdd(appdataAdd v){v2fAdd o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2fAdd,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.atlas=v.atlas;o.color=v.color;o.normal=UnityObjectToWorldNormal(v.normal);o.worldPos=mul(unity_ObjectToWorld,v.vertex).xyz;TRANSFER_VERTEX_TO_FRAGMENT(o);return o;}
fixed4 fragAdd(v2fAdd i):SV_Target {UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float2 uv=i.uv;if(_UseAtlas>.5&&i.atlas.z>0&&i.atlas.w>0)uv=i.atlas.xy+frac(uv)*i.atlas.zw;fixed4 c=tex2D(_MainTex,uv)*_Color*lerp(fixed4(1,1,1,1),i.color,_UseVertexColor);clip(c.a-_Cutoff);float3 n=normalize(i.normal);UNITY_LIGHT_ATTENUATION(atten,i,i.worldPos);float3 lightDir=normalize(UnityWorldSpaceLightDir(i.worldPos));return fixed4(c.rgb*_LightColor0.rgb*saturate(dot(n,lightDir))*atten,0);}
ENDHLSL
}
UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
} Fallback "Diffuse"
}

