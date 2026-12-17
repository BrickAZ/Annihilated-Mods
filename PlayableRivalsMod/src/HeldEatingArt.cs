using System.Text.Json;
using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime;
namespace PlayableRivals;

/// <summary>Optional adapted 13-frame hero sequence. Formal Held predation uses NativeAbsorb instead.</summary>
public sealed class HeldEatingArt:IDisposable
{
    public sealed class Frame
    {
        public string State{get;set;}=""; public string Letter{get;set;}=""; public string? File{get;set;}
        public float Duration{get;set;} public float Width{get;set;} public float Height{get;set;}
        public int[] Bounds{get;set;}=Array.Empty<int>();public float BaseX{get;set;}
    }
    private sealed class Manifest
    {public int Version{get;set;}public Dictionary<string,float[]> Attachments{get;set;}=new();public List<Frame> Frames{get;set;}=new();}
    private readonly Manifest manifest;private readonly Func<string,byte[]> read;
    private readonly Dictionary<string,Sprite> sprites=new();private readonly Dictionary<IntPtr,Image> layers=new();
    public IReadOnlyList<Frame> Frames=>manifest.Frames;
    public HeldEatingArt(Func<string,byte[]>? readAsset=null)
    {read=readAsset??HeldCharacterArt.ReadEmbedded;manifest=JsonSerializer.Deserialize<Manifest>(read("eating-art.json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Missing eating art");if(manifest.Version!=1||manifest.Frames.Count!=13)throw new InvalidDataException("Expected thirteen eating frames");}
    private Sprite Load(Frame f)
    {
        if(sprites.TryGetValue(f.State,out var s))return s;
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);if(!ImageConversion.LoadImage(tex,read(f.File!),false))throw new InvalidDataException(f.File);tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
        var b=f.Bounds;float w=b[2]-b[0],h=b[3]-b[1];s=Sprite.Create(tex,new Rect(b[0],tex.height-b[3],w,h),new Vector2((f.BaseX-b[0])/w,0),100);s.name="held/eating/"+f.Letter;sprites.Add(f.State,s);return s;
    }
    public bool Apply(Image actor,int bodyLook,string state)
    {
        if(actor==null)return false;
        if(state.StartsWith("hero_attack_",StringComparison.Ordinal))state=state[12..];
        if(state.Length==7&&state.StartsWith("skillC",StringComparison.Ordinal))state+="1";
        if(!manifest.Attachments.TryGetValue(bodyLook.ToString(),out var anchor))throw new ArgumentOutOfRangeException(nameof(bodyLook));
        var f=manifest.Frames.FirstOrDefault(x=>x.State==state);if(f==null){Clear(actor);return false;}
        if(f.File==null){Clear(actor);return true;}
        if(!layers.TryGetValue(actor.Pointer,out var layer))
        {var go=new GameObject("HeldEatingLayer",Il2CppType.Of<RectTransform>());go.layer=actor.gameObject.layer;go.transform.SetParent(actor.rectTransform,false);go.transform.SetAsFirstSibling();layer=go.AddComponent<Image>();layer.raycastTarget=false;layer.maskable=actor.maskable;layers.Add(actor.Pointer,layer);}
        var sprite=Load(f);layer.sprite=sprite;var rt=layer.rectTransform;rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);rt.pivot=new Vector2(sprite.pivot.x/sprite.rect.width,0);rt.sizeDelta=new Vector2(f.Width,f.Height);rt.anchoredPosition=new Vector2(anchor[0],anchor[1]);layer.color=actor.color;layer.material=actor.material;layer.enabled=true;return true;
    }
    public void SyncTint(Image actor){if(actor!=null&&layers.TryGetValue(actor.Pointer,out var layer))layer.color=actor.color;}
    public System.Collections.IEnumerator PlayStart(Image actor,int bodyLook)
    {for(int i=0;i<5;i++){Apply(actor,bodyLook,manifest.Frames[i].State);yield return new WaitForSecondsRealtime(manifest.Frames[i].Duration);}}
    public System.Collections.IEnumerator PlayEnd(Image actor,int bodyLook)
    {try{for(int i=5;i<13;i++){Apply(actor,bodyLook,manifest.Frames[i].State);yield return new WaitForSecondsRealtime(manifest.Frames[i].Duration);}}finally{Clear(actor);}}
    public System.Collections.IEnumerator PlayFull(Image actor,int bodyLook)
    {try{yield return PlayStart(actor,bodyLook);yield return PlayEnd(actor,bodyLook);}finally{Clear(actor);}}
    public void Clear(Image actor){if(actor!=null&&layers.Remove(actor.Pointer,out var layer)&&layer!=null){layer.gameObject.SetActive(false);UnityEngine.Object.Destroy(layer.gameObject);}}
    public void Dispose(){foreach(var l in layers.Values)if(l!=null)UnityEngine.Object.Destroy(l.gameObject);layers.Clear();foreach(var s in sprites.Values){UnityEngine.Object.Destroy(s.texture);UnityEngine.Object.Destroy(s);}sprites.Clear();}
}
