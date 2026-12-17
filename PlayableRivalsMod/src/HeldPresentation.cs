using UnityEngine;
using UnityEngine.UI;

namespace PlayableRivals;

/// <summary>Visuals only. The battle rules own HP, buffs, split death and weapon transfer.</summary>
public static class HeldPresentation
{
    // Caller must use the native action context with actionUserId=partner.
    public const string NativeAbsorb="@gosub Battle.SlimeNyoroAbsorbPresentation\n";
    public const string AbsorbCleanup="@despawn SlimeNyoroAbsorb\n@set xSwitchSlimeNyoroAbsorbActive=0\n";
    public const string StealCleanup="@despawn SlimeWeaponSteal\n@set xSwitchSlimeWeaponStealActive=0\n";
    public static string NativeSteal(int heldBodyLook)
    {
        if(heldBodyLook is not (1 or 2))throw new ArgumentOutOfRangeException(nameof(heldBodyLook));
        // Native boss script mirrors by playerType. Held is the OTHER soldier: use explicit body look.
        return "@despawn SlimeWeaponSteal if:xSwitchSlimeWeaponStealActive==1\n"+
            "@spawn SlimeWeaponSteal targetObject:\"{GetBattleTargetObjectName(\"partner\")}\" scale:"+(heldBodyLook==1?"1":"-1")+",1,1\n"+
            "@set xSwitchSlimeWeaponStealActive=1\n@gosub Battle.EnemyMotionRadialPulse\n";
    }
    public static System.Collections.IEnumerator ChangeForm(HeldCharacterArt art,Image actor,int look,bool predation,string state="wait1")
    {
        var color=actor.color;
        try
        {
            for(float t=0;t<.12f;t+=Time.unscaledDeltaTime){actor.color=new Color(color.r,color.g*.7f,color.b*.8f,color.a*(1-t/.12f));art.SyncTint(actor);yield return null;}
            art.Apply(actor,look,predation,state);
            for(float t=0;t<.2f;t+=Time.unscaledDeltaTime){actor.color=new Color(color.r,color.g,color.b,color.a*t/.2f);art.SyncTint(actor);yield return null;}
        }
        finally{if(actor!=null){actor.color=color;art.SyncTint(actor);}}
    }
    public static System.Collections.IEnumerator Split(HeldCharacterArt art,Image actor,Image piece)
    {
        var color=actor.color;var position=piece.rectTransform.position;var scale=piece.rectTransform.localScale;bool wasEnabled=piece.enabled,complete=false;
        var start=actor.rectTransform.TransformPoint(new Vector3(0,-actor.rectTransform.rect.height*.3f,0));piece.enabled=true;
        try
        {
            for(float t=0;t<.4f;t+=Time.unscaledDeltaTime)
            {float k=Mathf.Clamp01(t/.4f);var arc=actor.rectTransform.TransformVector(new Vector3(0,Mathf.Sin(k*Mathf.PI)*80,0));piece.rectTransform.position=Vector3.Lerp(start,position,k)+arc;piece.rectTransform.localScale=scale*Mathf.SmoothStep(0,1,k);actor.color=Color.Lerp(new Color(1,.3f,.4f,color.a),color,k);art.SyncTint(actor);yield return null;}
            complete=true;
        }
        finally{if(piece!=null){piece.rectTransform.position=position;piece.rectTransform.localScale=scale;piece.enabled=complete||wasEnabled;}if(actor!=null){actor.color=color;art.SyncTint(actor);}}
    }
    // Invoke only after the owned split is actually killed. This routine grants no reward.
    public static System.Collections.IEnumerator Consume(HeldCharacterArt art,Image actor,Image killedPiece)
    {
        var start=killedPiece.rectTransform.position;var scale=killedPiece.rectTransform.localScale;var color=killedPiece.color;bool wasEnabled=killedPiece.enabled;
        var end=actor.rectTransform.TransformPoint(new Vector3(0,actor.rectTransform.rect.height*.15f,0));
        bool complete=false;
        try
        {
            for(float t=0;t<.34f;t+=Time.unscaledDeltaTime)
            {float k=Mathf.Clamp01(t/.34f);killedPiece.rectTransform.position=Vector3.Lerp(start,end,k*k);killedPiece.rectTransform.localScale=scale*(1-k);killedPiece.color=new Color(color.r,color.g,color.b,color.a*(1-k));yield return null;}
            complete=true;
        }
        finally{if(killedPiece!=null){killedPiece.enabled=complete?false:wasEnabled;killedPiece.rectTransform.position=start;killedPiece.rectTransform.localScale=scale;killedPiece.color=color;}}
        yield return Activation(art,actor);
    }
    public static System.Collections.IEnumerator Activation(HeldCharacterArt art,Image actor)
    {
        var color=actor.color;
        try
        {for(float t=0;t<.55f;t+=Time.unscaledDeltaTime){float pulse=Mathf.Sin(t/.55f*Mathf.PI)*.65f;actor.color=Color.Lerp(color,new Color(1,.35f,.55f,color.a),pulse);art.SyncTint(actor);yield return null;}}
        finally{if(actor!=null){actor.color=color;art.SyncTint(actor);}}
    }
}
