using System.Text.Json;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableRivals;

/// <summary>Approved complete frames, registered into the native body coordinate system.</summary>
public sealed class HeldRegisteredArt : IDisposable
{
    public sealed class Frame
    {
        public int Look { get; set; }
        public string State { get; set; } = "";
        public string File { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public int TextureWidth { get; set; }
        public int TextureHeight { get; set; }
        public float Scale { get; set; }
        public float OffsetX { get; set; }
        public float OffsetY { get; set; }
    }
    public sealed class Manifest
    {
        public int Version { get; set; }
        public List<Frame> Poses { get; set; } = new();
    }
    private sealed class Binding
    {
        public Image Owner=null!, Layer=null!;
        public Sprite? Before, BeforeOverride, Applied;
        public Vector2 BeforeSize;
        public bool BeforeEnabled;
    }
    private readonly Func<string,byte[]> read;
    private readonly Dictionary<string,Frame> frames;
    private readonly Dictionary<string,Sprite> sprites=new();
    private readonly Dictionary<IntPtr,Binding> bindings=new();
    private readonly Manifest manifest;
    private bool disposed;
    public IReadOnlyList<Frame> Frames=>manifest.Poses;

    public HeldRegisteredArt(Func<string,byte[]>? readAsset=null)
    {
        read=readAsset??ReadEmbedded;
        manifest=JsonSerializer.Deserialize<Manifest>(read("registered-art.json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Missing registered Held manifest");
        if(manifest.Version!=3)throw new InvalidDataException("Unsupported registered Held manifest");
        frames=manifest.Poses.ToDictionary(f=>$"{f.Look}/{f.State}",StringComparer.Ordinal);
        foreach(var f in manifest.Poses)
            if(f.Width<=0||f.Height<=0||f.TextureWidth<=0||f.TextureHeight<=0||!float.IsFinite(f.Scale)||f.Scale<=0||!float.IsFinite(f.OffsetX)||!float.IsFinite(f.OffsetY))throw new InvalidDataException("Invalid frame transform: "+f.State);
    }
    private static byte[] ReadEmbedded(string file)
    {
        var assembly=typeof(HeldRegisteredArt).Assembly;
        string suffix="rivals/held/"+file;
        string name=assembly.GetManifestResourceNames().FirstOrDefault(n=>n.Replace('\\','/')==suffix)??throw new FileNotFoundException(suffix);
        using var stream=assembly.GetManifestResourceStream(name)??throw new FileNotFoundException(name);
        using var buffer=new MemoryStream();stream.CopyTo(buffer);return buffer.ToArray();
    }
    private Sprite Sprite(string path)
    {
        if(sprites.TryGetValue(path,out var value)&&value!=null)return value;
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
        if(!ImageConversion.LoadImage(texture,read(path),false)){UnityEngine.Object.Destroy(texture);throw new InvalidDataException(path);}
        texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
        value=UnityEngine.Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100);
        value.name="held/"+path;sprites[path]=value;return value;
    }
    public bool ApplyForProtagonist(Image owner,int protagonistLook,string state)=>Apply(owner,HeldNormalArt.OtherLook(protagonistLook),state);
    public bool Apply(Image owner,int bodyLook,string state)
    {
        if(disposed)throw new ObjectDisposedException(nameof(HeldRegisteredArt));
        if(owner==null)return false;
        state=HeldNormalArt.NormalizeState(state);
        if(!frames.TryGetValue($"{bodyLook}/{state}",out var f)){Clear(owner);return false;}
        if(!bindings.TryGetValue(owner.Pointer,out var b))
        {
            var go=new GameObject("HeldRegisteredFrame",Il2CppType.Of<RectTransform>());
            go.layer=owner.gameObject.layer;go.transform.SetParent(owner.rectTransform,false);
            var layer=go.AddComponent<Image>();layer.raycastTarget=false;layer.maskable=owner.maskable;
            layer.rectTransform.anchorMin=layer.rectTransform.anchorMax=new Vector2(0,1);
            layer.rectTransform.pivot=new Vector2(0,1);
            b=new Binding{Owner=owner,Layer=layer,Before=owner.sprite,BeforeOverride=owner.m_OverrideSprite,BeforeSize=owner.rectTransform.sizeDelta,BeforeEnabled=owner.enabled};
            bindings.Add(owner.Pointer,b);
        }
        var body=Sprite($"bodies/{bodyLook}/{state}.png");
        owner.sprite=body;owner.overrideSprite=body;b.Applied=body;
        owner.rectTransform.sizeDelta=new Vector2(f.Width,f.Height);owner.enabled=false;
        b.Layer.sprite=Sprite(f.File);b.Layer.color=owner.color;b.Layer.material=owner.material;
        b.Layer.rectTransform.localScale=Vector3.one;b.Layer.rectTransform.localRotation=Quaternion.identity;
        b.Layer.rectTransform.anchoredPosition=new Vector2(f.OffsetX,-f.OffsetY);
        b.Layer.rectTransform.sizeDelta=new Vector2(f.TextureWidth*f.Scale,f.TextureHeight*f.Scale);
        return true;
    }
    public void SyncTint(Image owner)
    {
        if(owner!=null&&bindings.TryGetValue(owner.Pointer,out var b))b.Layer.color=owner.color;
    }
    public void Clear(Image owner)
    {
        if(owner==null||!bindings.Remove(owner.Pointer,out var b))return;
        bool ownSprite=owner.sprite==b.Applied,ownOverride=owner.m_OverrideSprite==b.Applied;
        if(ownSprite)owner.sprite=b.Before;
        if(ownOverride)owner.overrideSprite=ownSprite?b.BeforeOverride:null;
        if(ownSprite&&ownOverride)owner.rectTransform.sizeDelta=b.BeforeSize;
        owner.enabled=b.BeforeEnabled;
        if(b.Layer!=null){b.Layer.gameObject.SetActive(false);UnityEngine.Object.Destroy(b.Layer.gameObject);}
    }
    public void Dispose()
    {
        if(disposed)return;
        foreach(var b in bindings.Values.ToArray())Clear(b.Owner);
        foreach(var sprite in sprites.Values){UnityEngine.Object.Destroy(sprite.texture);UnityEngine.Object.Destroy(sprite);}
        sprites.Clear();disposed=true;
    }
}
