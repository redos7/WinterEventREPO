using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace StarlightCabaret
{
    [HarmonyPatch]
    internal static class NativeExpressionSync
    {
        static readonly AccessTools.FieldRef<PlayerAvatar,Dictionary<int,float>> Values=AccessTools.FieldRefAccess<PlayerAvatar,Dictionary<int,float>>("playerExpressions");
        static readonly AccessTools.FieldRef<ExpressionSettings,bool> Stopped=AccessTools.FieldRefAccess<ExpressionSettings,bool>("stopExpressing");
        [HarmonyPatch(typeof(PlayerAvatar),nameof(PlayerAvatar.PlayerExpressionSet)),HarmonyPrefix]
        static bool Select(PlayerAvatar __instance,int _expressionIndex,float _percent)
        {
            if(!NativeCabaretClient.Viewing)return true;
            if(__instance!=PlayerAvatar.instance||!__instance.playerExpression||_expressionIndex<=0||_expressionIndex>=Math.Min(32,__instance.playerExpression.expressions.Count)||float.IsNaN(_percent)||float.IsInfinity(_percent))return false;
            Values(__instance)[_expressionIndex]=Mathf.Clamp(_percent,0,100);Stopped(__instance.playerExpression.expressions[_expressionIndex])=false;Tick();return false;
        }
        [HarmonyPatch(typeof(PlayerAvatar),nameof(PlayerAvatar.PlayerExpressionStop)),HarmonyPrefix]
        static bool Stop(PlayerAvatar __instance,int _expressionIndex)
        {
            if(!NativeCabaretClient.Viewing)return true;
            if(__instance==PlayerAvatar.instance&&__instance.playerExpression&&_expressionIndex>0&&_expressionIndex<__instance.playerExpression.expressions.Count){Values(__instance)[_expressionIndex]=0;Stopped(__instance.playerExpression.expressions[_expressionIndex])=true;}return false;
        }
        [HarmonyPatch(typeof(PlayerAvatar),nameof(PlayerAvatar.PlayerExpressionReset)),HarmonyPrefix]
        static bool Reset(PlayerAvatar __instance){if(!NativeCabaretClient.Viewing)return true;if(__instance==PlayerAvatar.instance)Values(__instance).Clear();return false;}
        static byte[] sent;static object connection;static float next;
        internal static void Tick()
        {
            if(!ReferenceEquals(connection,NativeCabaretClient.Client)){connection=NativeCabaretClient.Client;sent=null;next=0;}
            if(!NativeCabaretClient.SupportsExpressions||!PlayerAvatar.instance||Time.unscaledTime<next)return;
            var weights=new byte[32];
            foreach(var pair in Values(PlayerAvatar.instance))if(pair.Key>0&&pair.Key<weights.Length&&!float.IsNaN(pair.Value)&&!float.IsInfinity(pair.Value))weights[pair.Key]=(byte)Mathf.RoundToInt(Mathf.Clamp(pair.Value,0,100));
            if(sent!=null&&sent.SequenceEqual(weights))return;
            NativeCabaretClient.Expressions(weights);sent=weights;next=Time.unscaledTime+.15f;
        }
    }
    // Pure presentation: retain eye references/settings before removing gameplay
    // scripts from the remote clone. Never bind it to the local player's inputs.
    internal sealed class NativeGuestExpression
    {
        sealed class Eye
        {
            internal GameObject lid;internal Transform scale,upperX,upperZ,lowerX,lowerZ,pupil,offset;
            internal void Apply(EyeSettings pose,bool active,float blend)
            {
                if(lid)lid.SetActive(active);
                if(scale)scale.localScale=Vector3.Lerp(scale.localScale,Vector3.one,blend);
                Rotate(upperX,new Vector3(pose.upperLidClosedPercent,0,0),blend);
                Rotate(lowerX,new Vector3(pose.lowerLidClosedPercent,0,0),blend);
                Rotate(upperZ,new Vector3(0,0,pose.upperLidAngle),blend);
                Rotate(lowerZ,new Vector3(0,0,pose.lowerLidAngle),blend);
                if(pupil)pupil.localScale=Vector3.Lerp(pupil.localScale,Vector3.one*(active?pose.pupilSize:1),blend);
                Rotate(offset,new Vector3(pose.pupilOffsetRotationX,pose.pupilOffsetRotationY,0),blend);
            }
            static void Rotate(Transform t,Vector3 angle,float blend){if(t)t.localRotation=Quaternion.Slerp(t.localRotation,Quaternion.Euler(angle),blend);}
        }
        Eye left,right;ExpressionSettings[] settings;float[] weights;byte[] targets=new byte[32];
        internal static NativeGuestExpression Capture(PlayerExpression p)
        {
            if(!p||p.expressions==null||p.expressions.Count==0)return null;
            return new NativeGuestExpression {settings=p.expressions.ToArray(),weights=new float[p.expressions.Count],
                left=new Eye{lid=p.eyelidLeft,scale=p.eyelidLeftScale,upperX=p.leftUpperEyelidRotationX,upperZ=p.leftUpperEyeLidRotationZ,lowerX=p.leftLowerEyelidRotationX,lowerZ=p.leftLowerEyelidRotationZ,pupil=p.pupilLeftScale,offset=p.pupilLeftRotationOffset},
                right=new Eye{lid=p.eyelidRight,scale=p.eyelidRightScale,upperX=p.rightUpperEyelidRotationX,upperZ=p.rightUpperEyelidRotationZ,lowerX=p.rightLowerEyelidRotationX,lowerZ=p.rightLowerEyelidRotationZ,pupil=p.pupilRightScale,offset=p.pupilRightRotationOffset}};
        }
        internal void Set(JArray value)
        {
            Array.Clear(targets,0,targets.Length);
            if(value==null||value.Count!=targets.Length)return;
            for(int i=1;i<targets.Length;i++)if(value[i].Type==JTokenType.Integer)targets[i]=(byte)Mathf.Clamp((int)value[i],0,100);
        }
        // Screwed up for a moment (2.25, SnowHits: a snowball in the face): the lids shut most of the way, whatever face it wore.
        float flinchUntil;
        internal void Flinch(float until){flinchUntil=until;}
        internal void Apply()
        {
            bool active=false;float sum=0,blend=1-Mathf.Exp(-5*Time.unscaledDeltaTime);
            for(int i=1;i<weights.Length;i++){weights[i]=Mathf.Lerp(weights[i],i<targets.Length?targets[i]:0,blend);sum+=weights[i];}
            active=sum>.1f;weights[0]=active?0:100;
            bool flinch=Time.unscaledTime<flinchUntil;
            left.Apply(Squint(Blend(true),flinch),active||flinch,1-Mathf.Exp(-(flinch?40:20)*Time.unscaledDeltaTime));
            right.Apply(Squint(Blend(false),flinch),active||flinch,1-Mathf.Exp(-(flinch?40:20)*Time.unscaledDeltaTime));
        }
        static EyeSettings Squint(EyeSettings e,bool on){if(!on)return e;e.upperLidClosedPercent=Mathf.Max(e.upperLidClosedPercent,80);e.lowerLidClosedPercent=Mathf.Max(e.lowerLidClosedPercent,55);e.upperLidAngle=-12;e.lowerLidAngle=8;return e;}
        EyeSettings Blend(bool isLeft)
        {
            var result=new EyeSettings();float total=weights.Sum();if(total<=0)return result;
            for(int i=0;i<weights.Length;i++) {float w=weights[i]/total;var p=isLeft?settings[i].leftEye:settings[i].rightEye;
                result.upperLidAngle+=p.upperLidAngle*w;result.lowerLidAngle+=p.lowerLidAngle*w;
                result.upperLidClosedPercent+=p.upperLidClosedPercent*w;result.lowerLidClosedPercent+=p.lowerLidClosedPercent*w;
                result.pupilSize+=p.pupilSize*w;result.pupilOffsetRotationX+=p.pupilOffsetRotationX*w;result.pupilOffsetRotationY+=p.pupilOffsetRotationY*w;
            }return result;
        }
    }
}
