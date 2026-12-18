// Upgrade NOTE: upgraded instancing buffer 'PerDrawSprite' to new syntax.

// Upgrade NOTE: replaced 'mul(UNITY_MATRIX_MVP,*)' with 'UnityObjectToClipPos(*)'

// Thêm hỗ trợ UI Mask (Stencil) và RectMask2D (_ClipRect): đặt trong Scroll View / Mask sẽ bị cắt đúng
Shader "Custom/Shining" {
	Properties
	{
		[PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
		_Color ("Tint", Color) = (1,1,1,1)
		_ShininessColor ("Shininess Color",Color) = (1,1,1,1)
		_Width("Width",Float) = 0.1
		_TimeController ("Time",Range(0,1)) = 0
		_Intensity ("Intensity",Range(0,1)) = 0


		[MaterialToggle] PixelSnap ("Pixel snap", Float) = 0
		[HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
		[HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
		[PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
		[PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0

		// --- UI Mask (Stencil) ---
		[HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
		[HideInInspector] _Stencil ("Stencil ID", Float) = 0
		[HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
		[HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
		[HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
		[HideInInspector] _ColorMask ("Color Mask", Float) = 15

		[Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
	}
	SubShader
	{
		Tags
		{
			"Queue"="Transparent"
			"IgnoreProjector"="True"
			"RenderType"="Transparent"
			"PreviewType"="Plane"
			"CanUseSpriteAtlas"="True"
		}

		// UI Mask điều khiển qua các thuộc tính này
		Stencil
		{
			Ref [_Stencil]
			Comp [_StencilComp]
			Pass [_StencilOp]
			ReadMask [_StencilReadMask]
			WriteMask [_StencilWriteMask]
		}

		pass
		{
			Cull Off
			Lighting Off
			ZWrite Off
			ZTest [unity_GUIZTestMode]
			Blend One OneMinusSrcAlpha
			ColorMask [_ColorMask]

			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			#pragma target 2.0
			#pragma multi_compile_instancing
			#pragma multi_compile _ PIXELSNAP_ON
			#pragma multi_compile _ ETC1_EXTERNAL_ALPHA
			#pragma multi_compile_local _ UNITY_UI_CLIP_RECT
			#pragma multi_compile_local _ UNITY_UI_ALPHACLIP
			#include "UnityCG.cginc"
			#include "UnityUI.cginc"

		   #ifdef UNITY_INSTANCING_ENABLED

 		   UNITY_INSTANCING_BUFFER_START(PerDrawSprite)
		        // SpriteRenderer.Color while Non-Batched/Instanced.
		        fixed4 unity_SpriteRendererColorArray[UNITY_INSTANCED_ARRAY_SIZE];
		        // this could be smaller but that's how bit each entry is regardless of type
		        float4 unity_SpriteFlipArray[UNITY_INSTANCED_ARRAY_SIZE];
   	   	   UNITY_INSTANCING_BUFFER_END(PerDrawSprite)

   		   #define _RendererColor unity_SpriteRendererColorArray[unity_InstanceID]
  		   #define _Flip unity_SpriteFlipArray[unity_InstanceID]

		   #endif // instancing

		   CBUFFER_START(UnityPerDrawSprite)
           #ifndef UNITY_INSTANCING_ENABLED
               fixed4 _RendererColor;
               float4 _Flip;
           #endif
   		   	   float _EnableExternalAlpha;
		   CBUFFER_END

			sampler2D _MainTex;
			sampler2D _AlphaTex;


			fixed4 _Color;
			float4 _ShininessColor;
			float _Width;
			float _TimeController;
			float _Intensity;

			// RectMask2D
			float4 _ClipRect;

			struct Interpolater {
				float4 pos : POSITION;
				float2 uv : TEXCOORD0;
				float4 color    : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct v2f {
				float4 pos : SV_POSITION;
				float2 uv : TEXCOORD0;
				fixed4 color    : COLOR;
				float4 worldPosition : TEXCOORD1;
				UNITY_VERTEX_OUTPUT_STEREO
			};

			v2f vert (Interpolater i)
			{
				v2f o;
				UNITY_SETUP_INSTANCE_ID (i);
   				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

   				#ifdef UNITY_INSTANCING_ENABLED
   					 i.pos.xy *= _Flip.xy;
				#endif

				o.worldPosition = i.pos;
				o.pos = UnityObjectToClipPos (i.pos);
				o.uv = i.uv;
				o.color = i.color * _Color * _RendererColor;

				#ifdef PIXELSNAP_ON
    				o.pos = UnityPixelSnap (o.pos);
    			#endif

				return o;
			}

			fixed4 SampleSpriteTexture (float2 uv)
			{
  				fixed4 color = tex2D (_MainTex, uv);

				#if ETC1_EXTERNAL_ALPHA
   					fixed4 alpha = tex2D (_AlphaTex, uv);
    				color.a = lerp (color.a, alpha.r, _EnableExternalAlpha);
				#endif
    			return color;
			}

			float4 frag (v2f i) : COLOR
			{
				fixed4 c = SampleSpriteTexture (i.uv) * i.color;

				// RectMask2D: ngoài vùng cắt thì trong suốt
				#ifdef UNITY_UI_CLIP_RECT
					c.a *= UnityGet2DClipping (i.worldPosition.xy, _ClipRect);
				#endif

				#ifdef UNITY_UI_ALPHACLIP
					clip (c.a - 0.001);
				#endif

   				c.rgb *= c.a;

				float value = (i.uv.x  + i.uv.y );


				if(value < (2 * _TimeController +_Width ) && value > (2 * _TimeController  - _Width) )
				{
					float blur = (1 - abs( (2 * _TimeController) - value)/ _Width) * _Intensity;
					return lerp(c,_ShininessColor * c.a,blur) ;
				}

				return c;
			}


			ENDCG
		}
	}
	FallBack "Diffuse"
}