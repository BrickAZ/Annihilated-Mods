using Il2CppTMPro;
using UnityEngine;
using UnityEngine.UI;
namespace PlayableRivals;

/// <summary>Held-specific UI assets. No global priest or protagonist replacement is registered.</summary>
public sealed class HeldUiArt:IDisposable
{
    private readonly Func<string,byte[]> read;private readonly Dictionary<string,Sprite> sprites=new();private readonly Dictionary<string,Texture2D> textures=new();
    private readonly Dictionary<IntPtr,(Image Owner,Sprite? Before,Sprite? BeforeOverride,Sprite Applied)> images=new();
    private readonly Dictionary<IntPtr,(TMP_Text Owner,string Before,string Applied)> labels=new();
    public HeldUiArt(Func<string,byte[]>? readAsset=null){read=readAsset??HeldCharacterArt.ReadEmbedded;}
    public Sprite Dot(int heldBodyLook,bool predation=false,bool dead=false)
    {
        if(heldBodyLook is not (1 or 2))throw new ArgumentOutOfRangeException(nameof(heldBodyLook));
        return Get($"ui/dot/{heldBodyLook}-{(predation?"predation":"normal")}-{(dead?"dead":"standing")}.png","dot",new Rect(0,0,24,24));
    }
    public Sprite Portrait(int heldBodyLook,bool selection=false)
    {
        if(heldBodyLook is not (1 or 2))throw new ArgumentOutOfRangeException(nameof(heldBodyLook));
        var frame=heldBodyLook==1?(selection?new Rect(0,80,825,550):new Rect(120,200,610,205)):(selection?new Rect(0,120,825,550):new Rect(140,260,580,195));
        return Get($"ui/portrait-{heldBodyLook}.png",selection?"select":"profile",frame);
    }
    public Sprite Icon(string name)=>name switch
    {
        "form-on" or "form-off" or "fake-sword" or "split" or "activation" or "strength" or "focus" or "absorb"=>Get("ui/"+name+".png","icon",null),
        _=>throw new ArgumentOutOfRangeException(nameof(name))
    };
    private Sprite Get(string file,string kind,Rect? topLeftFrame)
    {
        string key=file+":"+kind;if(sprites.TryGetValue(key,out var sprite)&&sprite!=null)return sprite;
        if(!textures.TryGetValue(file,out var tex)||tex==null){tex=new Texture2D(2,2,TextureFormat.RGBA32,false){hideFlags=HideFlags.DontUnloadUnusedAsset};if(!ImageConversion.LoadImage(tex,read(file),false))throw new InvalidDataException(file);if(kind=="dot"&&(tex.width!=24||tex.height!=24)){UnityEngine.Object.Destroy(tex);throw new InvalidDataException("Held dot must be 24x24: "+file);}tex.filterMode=kind=="dot"?FilterMode.Point:FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;textures[file]=tex;}
        Rect frame;
        if(topLeftFrame is Rect r){frame=new Rect(r.x,tex.height-r.y-r.height,r.width,r.height);if(frame.xMin<0||frame.yMin<0||frame.xMax>tex.width||frame.yMax>tex.height)throw new InvalidDataException("Portrait crop outside texture");}
        else
        {var p=tex.GetPixels32();int x0=tex.width,y0=tex.height,x1=0,y1=0;for(int y=0;y<tex.height;y++)for(int x=0;x<tex.width;x++)if(p[y*tex.width+x].a>8){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}frame=new Rect(x0,y0,x1-x0+1,y1-y0+1);}
        sprite=Sprite.Create(tex,frame,new Vector2(.5f,.5f),100);sprite.name="held/"+key;sprite.hideFlags=HideFlags.DontUnloadUnusedAsset;sprites[key]=sprite;return sprite;
    }
    private void Bind(Image owner,Sprite value)
    {if(!images.TryGetValue(owner.Pointer,out var b))b=(owner,owner.sprite,owner.m_OverrideSprite,value);images[owner.Pointer]=(owner,b.Before,b.BeforeOverride,value);owner.sprite=value;owner.overrideSprite=value;}
    private void Bind(TMP_Text owner,string value)
    {if(!labels.TryGetValue(owner.Pointer,out var b))b=(owner,owner.text,value);labels[owner.Pointer]=(owner,b.Before,value);owner.text=value;}
    public void ApplyStatus(Image portrait,Image form,TMP_Text label,int protagonistLook,bool predation,int battleStrength,int focus)
    {
        int look=HeldNormalArt.OtherLook(protagonistLook);Bind(portrait,Portrait(look));Bind(form,Icon(predation?"form-on":"form-off"));
        Bind(label,$"赫德 · {(predation?"捕食形态 · 受到伤害 +50%":"普通态")}\n本场力量 +{battleStrength}　专注 {focus}");
    }
    public void ApplySelection(Image portrait,int protagonistLook)=>Bind(portrait,Portrait(HeldNormalArt.OtherLook(protagonistLook),true));
    public void ApplyDot(Image image,int protagonistLook,bool predation=false,bool dead=false)=>Bind(image,Dot(HeldNormalArt.OtherLook(protagonistLook),predation,dead));
    public void Clear()
    {
        foreach(var b in images.Values)if(b.Owner!=null)
        {bool ownSprite=b.Owner.sprite==b.Applied,ownOverride=b.Owner.m_OverrideSprite==b.Applied;if(ownSprite)b.Owner.sprite=b.Before;if(ownOverride)b.Owner.overrideSprite=ownSprite?b.BeforeOverride:null;}images.Clear();
        foreach(var b in labels.Values)if(b.Owner!=null&&b.Owner.text==b.Applied)b.Owner.text=b.Before;labels.Clear();
    }
    public void Dispose(){Clear();foreach(var s in sprites.Values)UnityEngine.Object.Destroy(s);foreach(var t in textures.Values)UnityEngine.Object.Destroy(t);sprites.Clear();textures.Clear();}
}
