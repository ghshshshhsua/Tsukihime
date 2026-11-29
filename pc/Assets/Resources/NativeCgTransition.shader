Shader "Moonlit/NativeCgTransition"
{
 Properties { [PerRendererData] _MainTex("Previous screen",2D)="black" {} _Rule("Original rule",2D)="white" {} _Masked("Masked",Float)=0 _Progress("Quantized progress",Float)=0 _Softness("Native pixel softness",Float)=128 }
 SubShader {
 Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
 Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode] Blend SrcAlpha OneMinusSrcAlpha
 Pass { CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
 struct v2f {float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;};
 sampler2D _MainTex,_Rule;float _Masked,_Progress,_Softness;
 v2f vert(appdata v){v2f o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
 fixed4 frag(v2f i):SV_Target {
 float alpha=1-_Progress;
 if(_Masked>.5){float center=(255+2*_Softness)*_Progress-_Softness;float t=saturate((tex2D(_Rule,i.uv).r*255-center+_Softness*.5)/_Softness);alpha=t*t*(3-2*t);}
 fixed4 c=tex2D(_MainTex,i.uv);c.a=alpha;return c;
 }
 ENDCG }
 }
}
