Shader "Moonlit/NativeCompositionCanvas"
{
 Properties { [PerRendererData] _MainTex("Completed group",2D)="white"{} }
 SubShader
 {
  Tags{"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Cull Off ZWrite Off ZTest Always
  GrabPass{}
  Pass
  {
   Blend One Zero
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "NativeCompositionBlend.cginc"
   sampler2D _MainTex,_GrabTexture;float _Mode;
   struct Input{float4 vertex:POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;};
   struct Output{float4 vertex:SV_POSITION;float2 uv:TEXCOORD0;float4 color:COLOR;float4 grab:TEXCOORD1;};
   Output vert(Input v){Output o;o.vertex=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;o.grab=ComputeGrabScreenPos(o.vertex);return o;}
   float4 frag(Output i):SV_Target
   {
    float4 s=tex2D(_MainTex,i.uv);float4 b=tex2Dproj(_GrabTexture,UNITY_PROJ_COORD(i.grab));
    if(_Mode==2)return float4(s.rgb*i.color.rgb,1);
    float3 rgb=s.rgb*i.color.rgb;if(_Mode==42)rgb=min(1,rgb/max(s.a,0.000001));
    float opacity=s.a*i.color.a;
    if(opacity<=0&&(_Mode==27||_Mode==29||(_Mode>=31&&_Mode<=42)||_Mode==45))return b;
    if(_Mode==45)return float4(b.rgb*b.a*(1-opacity)+rgb*opacity,1);
    return float4(NativeCompositionColor(b.rgb,rgb,opacity,(int)_Mode),1);
   }
   ENDCG
  }
 }
}
