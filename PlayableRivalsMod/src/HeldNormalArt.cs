using System.Text.Json;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableRivals;

/// <summary>Normal-form artwork only. The caller owns role/stance activation.</summary>
public sealed class HeldNormalArt : IDisposable
{
    public sealed class Pose
    {
        public int Look { get; set; }
        public string State { get; set; } = "";
        public string Body { get; set; } = "";
        public string Kind { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public float[] Head { get; set; } = Array.Empty<float>();
        public float[] Arm { get; set; } = Array.Empty<float>();
        public bool Link { get; set; }
        public bool Passthrough { get; set; }
    }
    public sealed class Manifest
    {
        public int Version { get; set; }
        public Dictionary<string,Dictionary<string,float[]>> Parts { get; set; } = new();
        public List<Pose> Poses { get; set; } = new();
    }
    private sealed class Binding
    {
        public Image Owner = null!;
        public Image[] Layers = null!;
        public Sprite? Before;
        public Sprite? BeforeOverride;
        public Sprite? Applied;
        public Vector2 BeforeSize;
    }
    private readonly Func<string,byte[]> read;
    private readonly Manifest manifest;
    private readonly Dictionary<string,Pose> poses;
    private readonly Dictionary<string,Texture2D> textures = new();
    private readonly Dictionary<string,Sprite> sprites = new();
    private readonly Dictionary<IntPtr,Binding> bindings = new();
    private static readonly Dictionary<string,string> embeddedNames = typeof(HeldNormalArt).Assembly
        .GetManifestResourceNames().ToDictionary(n=>n.Replace('\\','/'),n=>n,StringComparer.Ordinal);
    public IReadOnlyList<Pose> Poses => manifest.Poses;

    public HeldNormalArt(Func<string,byte[]>? readAsset = null)
    {
        read=readAsset ?? ReadEmbedded;
        manifest=JsonSerializer.Deserialize<Manifest>(read("normal-art.json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true}) ?? throw new InvalidDataException("Held normal art manifest missing");
        if(manifest.Version!=1) throw new InvalidDataException("Unsupported Held normal art manifest");
        poses=manifest.Poses.ToDictionary(p=>$"{p.Look}/{p.State}",StringComparer.Ordinal);
    }
    private static byte[] ReadEmbedded(string file)
    {
        if(!embeddedNames.TryGetValue("rivals/held/"+file,out var actualName))throw new FileNotFoundException("Held artwork missing",file);
        using var s=typeof(HeldNormalArt).Assembly.GetManifestResourceStream(actualName) ?? throw new FileNotFoundException("Held artwork missing",file);
        using var m=new MemoryStream();s.CopyTo(m);return m.ToArray();
    }
    public static int OtherLook(int protagonistLook) => protagonistLook switch {1=>2,2=>1,_=>throw new ArgumentOutOfRangeException(nameof(protagonistLook))};
    public static string NormalizeState(string state)
    {
        if(state.StartsWith("player1_attack_",StringComparison.Ordinal) || state.StartsWith("player2_attack_",StringComparison.Ordinal)) return state[15..];
        return state;
    }
    public bool ApplyForProtagonist(Image owner,int protagonistLook,string state) => Apply(owner,OtherLook(protagonistLook),state);
    public bool Apply(Image owner,int bodyLook,string state)
    {
        if(owner==null) return false;
        state=NormalizeState(state);
        if(!poses.TryGetValue($"{bodyLook}/{state}",out var pose)) {Clear(owner);return false;}
        if(!bindings.TryGetValue(owner.Pointer,out var binding))
        {
            binding=new Binding{Owner=owner,Before=owner.sprite,BeforeOverride=owner.overrideSprite,BeforeSize=owner.rectTransform.sizeDelta,Layers=new Image[3]};
            string[] names={"Link","Head","Arm"};
            for(int i=0;i<3;i++)
            {
                var go=new GameObject("HeldNormal"+names[i],Il2CppType.Of<RectTransform>());
                go.layer=owner.gameObject.layer;go.transform.SetParent(owner.rectTransform,false);
                var img=go.AddComponent<Image>();img.raycastTarget=false;img.maskable=owner.maskable;
                img.rectTransform.anchorMin=Vector2.zero;img.rectTransform.anchorMax=Vector2.zero;img.rectTransform.pivot=new Vector2(.5f,.5f);
                binding.Layers[i]=img;
            }
            bindings.Add(owner.Pointer,binding);
        }
        var body=Sprite("bodies/"+pose.Body+".png");
        owner.sprite=body;owner.overrideSprite=body;owner.rectTransform.sizeDelta=new Vector2(pose.Width,pose.Height);
        binding.Applied=body;
        foreach(var layer in binding.Layers){layer.gameObject.SetActive(!pose.Passthrough);layer.color=owner.color;}
        if(pose.Passthrough)return true;
        var pieces=manifest.Parts[bodyLook.ToString(System.Globalization.CultureInfo.InvariantCulture)];
        SetPart(binding.Layers[1],Sprite("slime"+bodyLook+".png",pieces["head"]),pose.Head,pose.Height);
        SetPart(binding.Layers[2],Sprite("slime"+bodyLook+".png",pieces["arm"]),pose.Arm,pose.Height);
        var head=pose.Head;var arm=pose.Arm;
        Vector2 start=new(head[0],head[1]);Vector2 finish=new(arm[0],arm[1]);
        var delta=finish-start;
        var bridge=new[]{(start.x+finish.x)/2,(start.y+finish.y)/2,Math.Min(head[2]*.35f,arm[2]*.25f),delta.magnitude,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg-90};
        SetPart(binding.Layers[0],Sprite("slime"+bodyLook+".png",pieces["link"]),bridge,pose.Height);
        binding.Layers[0].gameObject.SetActive(pose.Link);
        return true;
    }
    private static void SetPart(Image image,Sprite sprite,float[] p,int height)
    {
        image.sprite=sprite;image.rectTransform.sizeDelta=new Vector2(p[2],p[3]);
        image.rectTransform.anchoredPosition3D=new Vector3(p[0],height-p[1],0);
        image.rectTransform.localRotation=Quaternion.Euler(0,0,-p[4]);
    }
    private Sprite Sprite(string file,float[]? crop=null)
    {
        string key=file+(crop==null?"":"/"+string.Join(",",crop));
        if(sprites.TryGetValue(key,out var cached)&&cached!=null)return cached;
        if(!textures.TryGetValue(file,out var tex)||tex==null)
        {
            tex=new Texture2D(2,2,TextureFormat.RGBA32,false){name="held/"+file,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            if(!ImageConversion.LoadImage(tex,read(file),true))throw new InvalidDataException(file);
            textures[file]=tex;
        }
        var rect=crop==null?new Rect(0,0,tex.width,tex.height):new Rect(crop[0],tex.height-crop[1]-crop[3],crop[2],crop[3]);
        var sprite=UnityEngine.Sprite.Create(tex,rect,new Vector2(.5f,.5f),100);
        sprite.name="held/"+file;sprites[key]=sprite;return sprite;
    }
    public void SyncTint(Image owner)
    {
        if(owner!=null&&bindings.TryGetValue(owner.Pointer,out var b))foreach(var layer in b.Layers)if(layer!=null)layer.color=owner.color;
    }
    public void Clear(Image owner)
    {
        if(owner==null||!bindings.Remove(owner.Pointer,out var b))return;
        if(owner.sprite==b.Applied){owner.sprite=b.Before;owner.overrideSprite=b.BeforeOverride;owner.rectTransform.sizeDelta=b.BeforeSize;}
        foreach(var layer in b.Layers)if(layer!=null){layer.gameObject.SetActive(false);UnityEngine.Object.Destroy(layer.gameObject);}
    }
    public void Dispose()
    {
        foreach(var b in bindings.Values.ToArray())if(b.Owner!=null)Clear(b.Owner);
        bindings.Clear();
        foreach(var s in sprites.Values)if(s!=null)UnityEngine.Object.Destroy(s);
        foreach(var t in textures.Values)if(t!=null)UnityEngine.Object.Destroy(t);
        sprites.Clear();textures.Clear();
    }
}
