using System.Text.Json;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableRivals;

/// <summary>Birkin-inspired Held artwork. The role controller owns stance and action timing.</summary>
public sealed class HeldPredationArt : IDisposable
{
    public sealed class Part
    {
        public string File { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public float[] Crop { get; set; } = Array.Empty<float>();
    }
    public sealed class Pose
    {
        public int Look { get; set; }
        public string State { get; set; } = "";
        public string Body { get; set; } = "";
        public string Kind { get; set; } = "";
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Passthrough { get; set; }
        public float[] Shoulder { get; set; } = Array.Empty<float>();
        public float[] Elbow { get; set; } = Array.Empty<float>();
        public float[] Hand { get; set; } = Array.Empty<float>();
        public float Scale { get; set; } = .27f;
        public float Rotation { get; set; }
        public float? HandRotation { get; set; }
        public float? HandSize { get; set; }
        public float ArmWidth { get; set; } = 1;
        public string Gesture { get; set; } = "relax";
        public string HandOwner { get; set; } = "soldier";
        public string ShoulderView { get; set; } = "near";
        public float ShoulderWidth { get; set; } = 174;
        public float WristWidth { get; set; } = 1;
        public bool ArmBehindBody { get; set; }
        // Reviewed native-source UV rectangles, not painted replacements.
        public float[][] OcclusionRects { get; set; } = Array.Empty<float[]>();
        public float[][] BodyRects { get; set; } = Array.Empty<float[]>();
    }
    public sealed class Manifest
    {
        public int Version { get; set; }
        public Dictionary<string,Dictionary<string,Part>> Parts { get; set; } = new();
        public List<Pose> Poses { get; set; } = new();
    }
    private sealed class Binding
    {
        public Image Owner = null!;
        public CanvasRenderer Arm = null!;
        public CanvasRenderer BodyDepth = null!, Occlusion = null!;
        public CanvasRenderer NativeBody = null!;
        public bool BeforeEnabled;
        public Image Hand = null!;
        public Image Shoulder = null!;
        public Sprite? Before, BeforeOverride, Applied;
        public Vector2 BeforeSize;
    }
    private readonly Func<string,byte[]> read;
    private readonly Manifest manifest;
    private readonly Dictionary<string,Pose> poses;
    private readonly Dictionary<string,Texture2D> textures=new();
    private readonly Dictionary<string,Sprite> sprites=new();
    private readonly Dictionary<string,Mesh> meshes=new();
    private readonly Dictionary<IntPtr,Binding> bindings=new();
    private static readonly Dictionary<string,string> embeddedNames=typeof(HeldPredationArt).Assembly.GetManifestResourceNames().ToDictionary(n=>n.Replace('\\','/'),n=>n,StringComparer.Ordinal);
    public IReadOnlyList<Pose> Poses=>manifest.Poses;

    public HeldPredationArt(Func<string,byte[]>? readAsset=null)
    {
        read=readAsset??ReadEmbedded;
        manifest=JsonSerializer.Deserialize<Manifest>(read("predation-art.json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Held predation manifest missing");
        if(manifest.Version!=1&&manifest.Version!=2)throw new InvalidDataException("Unsupported Held predation manifest");
        poses=manifest.Poses.ToDictionary(p=>$"{p.Look}/{p.State}",StringComparer.Ordinal);
        foreach(var p in manifest.Poses.Where(p=>!p.Passthrough))
        {
            if(p.Shoulder.Length!=2||p.Elbow.Length!=2||p.Hand.Length!=2)throw new InvalidDataException("Missing explicit soldier joints: "+p.Body);
            if(p.HandOwner=="external-weapon"&&p.Gesture!="covered")throw new InvalidDataException("Foreign weapon cannot use a mutant hand: "+p.Body);
        }
    }
    private static byte[] ReadEmbedded(string file)
    {
        if(!embeddedNames.TryGetValue("rivals/held/"+file,out var name))throw new FileNotFoundException("Held predation artwork missing",file);
        using var s=typeof(HeldPredationArt).Assembly.GetManifestResourceStream(name)??throw new FileNotFoundException(file);
        using var m=new MemoryStream();s.CopyTo(m);return m.ToArray();
    }
    public bool ApplyForProtagonist(Image owner,int protagonistLook,string state)=>Apply(owner,HeldNormalArt.OtherLook(protagonistLook),state);
    public bool Apply(Image owner,int bodyLook,string state)
    {
        if(owner==null)return false;
        state=HeldNormalArt.NormalizeState(state);
        if(!poses.TryGetValue($"{bodyLook}/{state}",out var p)){Clear(owner);return false;}
        if(!bindings.TryGetValue(owner.Pointer,out var b))
        {
            b=new Binding{Owner=owner,Before=owner.sprite,BeforeOverride=owner.overrideSprite,BeforeSize=owner.rectTransform.sizeDelta,BeforeEnabled=owner.enabled};
            b.NativeBody=NativeLayer(owner,"HeldPredationBodyReplacement");
            var root=new GameObject("HeldPredationArm",Il2CppType.Of<RectTransform>());root.layer=owner.gameObject.layer;root.transform.SetParent(owner.rectTransform,false);
            var rt=root.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.zero;rt.anchoredPosition=Vector2.zero;
            b.Arm=root.AddComponent<CanvasRenderer>();b.Arm.materialCount=1;
            b.BodyDepth=NativeLayer(owner,"HeldPredationBodyDepth");
            var shoulder=new GameObject("HeldPredationShoulder",Il2CppType.Of<RectTransform>());shoulder.layer=owner.gameObject.layer;shoulder.transform.SetParent(owner.rectTransform,false);
            b.Shoulder=shoulder.AddComponent<Image>();b.Shoulder.raycastTarget=false;b.Shoulder.maskable=owner.maskable;
            b.Shoulder.rectTransform.anchorMin=b.Shoulder.rectTransform.anchorMax=Vector2.zero;b.Shoulder.rectTransform.pivot=new Vector2(.5f,.5f);
            var hand=new GameObject("HeldPredationHand",Il2CppType.Of<RectTransform>());hand.layer=owner.gameObject.layer;hand.transform.SetParent(owner.rectTransform,false);
            b.Hand=hand.AddComponent<Image>();b.Hand.raycastTarget=false;b.Hand.maskable=owner.maskable;
            b.Hand.rectTransform.anchorMin=b.Hand.rectTransform.anchorMax=Vector2.zero;b.Hand.rectTransform.pivot=new Vector2(.5f,.5f);
            b.Occlusion=NativeLayer(owner,"HeldPredationOcclusion");
            bindings.Add(owner.Pointer,b);
        }
        var body=Sprite("bodies/"+p.Body+".png");owner.sprite=body;owner.overrideSprite=body;owner.rectTransform.sizeDelta=new Vector2(p.Width,p.Height);b.Applied=body;
        bool replaceBody=!p.Passthrough&&p.BodyRects.Length>0;
        owner.enabled=replaceBody?false:b.BeforeEnabled;b.NativeBody.gameObject.SetActive(replaceBody);
        bool separateHand=p.Gesture=="fist"||p.Gesture=="palm";
        b.Arm.gameObject.SetActive(!p.Passthrough);b.Shoulder.gameObject.SetActive(!p.Passthrough);b.Hand.gameObject.SetActive(!p.Passthrough&&separateHand);
        b.BodyDepth.gameObject.SetActive(!p.Passthrough&&p.ArmBehindBody);b.Occlusion.gameObject.SetActive(!p.Passthrough&&p.OcclusionRects.Length>0);
        if(p.Passthrough)return true;
        var parts=manifest.Parts[bodyLook.ToString(System.Globalization.CultureInfo.InvariantCulture)];
        SetNativeLayer(b.NativeBody,owner,p,true);
        b.Arm.SetMaterial(owner.materialForRendering,0);b.Arm.SetTexture(Texture(parts["arm"].File));b.Arm.SetMesh(ArmMesh(p));b.Arm.SetColor(owner.color);
        SetNativeLayer(b.BodyDepth,owner,p,true);SetNativeLayer(b.Occlusion,owner,p,false);
        var shoulderPart=parts[p.ShoulderView=="back"?"shoulderBack":"shoulder"];b.Shoulder.sprite=Sprite(shoulderPart.File,shoulderPart.Crop);b.Shoulder.color=owner.color;
        float shoulderWidth=p.ShoulderWidth*p.Scale/.27f;
        b.Shoulder.rectTransform.sizeDelta=new Vector2(shoulderWidth,shoulderWidth*shoulderPart.Crop[3]/shoulderPart.Crop[2]);
        b.Shoulder.rectTransform.anchoredPosition=new Vector2(p.Shoulder[0],p.Height-p.Shoulder[1]);
        b.Shoulder.rectTransform.localRotation=Quaternion.Euler(0,0,-p.Rotation);
        b.Shoulder.rectTransform.localScale=new Vector3(p.ShoulderView=="back"&&p.Look==2?-1:1,1,1);
        if(separateHand)
        {
            var handPart=parts[p.Gesture];b.Hand.sprite=Sprite(handPart.File,handPart.Crop);b.Hand.color=owner.color;
            float size=p.HandSize??(p.Gesture=="palm"?126:96);size*=p.Scale/.27f;
            b.Hand.rectTransform.sizeDelta=new Vector2(size,size*handPart.Crop[3]/handPart.Crop[2]);
            b.Hand.rectTransform.anchoredPosition=new Vector2(p.Hand[0],p.Height-p.Hand[1]);
            var dir=V(p.Hand)-V(p.Elbow);float angle=p.HandRotation??(Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg-90);
            b.Hand.rectTransform.localRotation=Quaternion.Euler(0,0,-angle);
        }
        return true;
    }
    private static CanvasRenderer NativeLayer(Image owner,string name)
    {
        var go=new GameObject(name,Il2CppType.Of<RectTransform>());go.layer=owner.gameObject.layer;go.transform.SetParent(owner.rectTransform,false);
        var rt=go.GetComponent<RectTransform>();rt.anchorMin=rt.anchorMax=rt.pivot=Vector2.zero;rt.anchoredPosition=Vector2.zero;
        var renderer=go.AddComponent<CanvasRenderer>();renderer.materialCount=1;return renderer;
    }
    private void SetNativeLayer(CanvasRenderer renderer,Image owner,Pose p,bool wholeBody)
    {
        if(!renderer.gameObject.activeSelf)return;
        string key=$"native/{p.Look}/{p.State}/{wholeBody}";
        if(!meshes.TryGetValue(key,out var mesh))
        {
            var rects=wholeBody?(p.BodyRects.Length>0?p.BodyRects:new[]{new float[]{0,0,p.Width,p.Height}}):p.OcclusionRects;
            var vertices=new Vector3[rects.Length*4];var uv=new Vector2[vertices.Length];var triangles=new int[rects.Length*6];
            for(int i=0;i<rects.Length;i++)
            {
                var r=rects[i];int v=i*4,t=i*6;
                vertices[v]=new(r[0],p.Height-r[1],0);vertices[v+1]=new(r[0]+r[2],p.Height-r[1],0);
                vertices[v+2]=new(r[0],p.Height-r[1]-r[3],0);vertices[v+3]=new(r[0]+r[2],p.Height-r[1]-r[3],0);
                for(int j=0;j<4;j++)uv[v+j]=new(vertices[v+j].x/p.Width,vertices[v+j].y/p.Height);
                triangles[t]=v;triangles[t+1]=v+1;triangles[t+2]=v+2;triangles[t+3]=v+2;triangles[t+4]=v+1;triangles[t+5]=v+3;
            }
            mesh=new Mesh{name="held/"+key};mesh.vertices=vertices;mesh.uv=uv;mesh.colors32=Enumerable.Repeat(new Color32(255,255,255,255),vertices.Length).ToArray();mesh.triangles=triangles;mesh.RecalculateBounds();meshes[key]=mesh;
        }
        renderer.SetMaterial(owner.materialForRendering,0);renderer.SetTexture(Texture("bodies/"+p.Body+".png"));renderer.SetMesh(mesh);renderer.SetColor(owner.color);
    }
    private static Vector2 V(float[] p)=>new(p[0],p[1]);
    private Mesh ArmMesh(Pose p)
    {
        var key=$"{p.Look}/{p.State}";if(meshes.TryGetValue(key,out var cached)&&cached!=null)return cached;
        var part=manifest.Parts[p.Look.ToString(System.Globalization.CultureInfo.InvariantCulture)]["arm"];
        float cx0=p.Look==1?490:490,cx1=p.Look==1?500:330,cx2=p.Look==1?590:310,cx3=p.Look==1?600:320;
        Vector2 s=V(p.Shoulder),e=V(p.Elbow),h=V(p.Hand),direction=(h-e).normalized;
        float wristInset=p.Gesture=="covered"?0:Math.Min((h-e).magnitude*.45f,(p.Gesture=="relax"?48:34)*(p.Scale/.27f));
        var w=h-direction*wristInset;
        float end=p.Gesture=="relax"?part.Height:p.Gesture=="covered"?1130:1180;
        var rows=new List<float>{650,820,1130,end};for(float y=656;y<end;y+=12)rows.Add(y);rows=rows.Distinct().OrderBy(y=>y).ToList();
        var vertices=new Vector3[rows.Count*2];var uv=new Vector2[vertices.Length];var colors=Enumerable.Repeat(new Color32(255,255,255,255),vertices.Length).ToArray();var triangles=new int[(rows.Count-1)*6];
        for(int i=0;i<rows.Count;i++)
        {
            float y=rows[i],cx;Vector2 center,right;
            cx=y<=820?Mathf.Lerp(cx0,cx1,(y-500)/320):y<=1130?Mathf.Lerp(cx1,cx2,(y-820)/310):Mathf.Lerp(cx2,cx3,(y-1130)/210);
            if(y<=1130)
            {float t=(y-650)/480,u=1-t;center=s*(u*u)+e*(2*u*t)+w*(t*t);var d=((e-s)*u+(w-e)*t).normalized;right=new Vector2(d.y,-d.x);}
            else{center=w+direction*(y-1130)*p.Scale;right=new Vector2(direction.y,-direction.x);}
            for(int side=0;side<2;side++)
            {float x=side*part.Width,rootTaper=Mathf.Lerp(.7f,1,Mathf.Clamp01((y-650)/100)),perspective=Mathf.Lerp(1,p.WristWidth,Mathf.Clamp01((y-820)/310));var v=center+right*((x-cx)*p.Scale*p.ArmWidth*rootTaper*perspective);vertices[i*2+side]=new Vector3(v.x,p.Height-v.y,0);uv[i*2+side]=new Vector2(side,1-y/part.Height);}
            if(i<rows.Count-1){int j=i*6,a=i*2;triangles[j]=a;triangles[j+1]=a+1;triangles[j+2]=a+2;triangles[j+3]=a+2;triangles[j+4]=a+1;triangles[j+5]=a+3;}
        }
        var mesh=new Mesh{name="held/predation/"+key};mesh.vertices=vertices;mesh.uv=uv;mesh.colors32=colors;mesh.triangles=triangles;mesh.RecalculateBounds();meshes[key]=mesh;return mesh;
    }
    private Texture2D Texture(string file)
    {
        if(textures.TryGetValue(file,out var cached)&&cached!=null)return cached;
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){name="held/"+file,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        if(!ImageConversion.LoadImage(tex,read(file),true))throw new InvalidDataException(file);textures[file]=tex;return tex;
    }
    private Sprite Sprite(string file,float[]? crop=null)
    {
        string key=file+(crop==null?"":"/"+string.Join(",",crop));if(sprites.TryGetValue(key,out var cached)&&cached!=null)return cached;
        var t=Texture(file);var rect=crop==null?new Rect(0,0,t.width,t.height):new Rect(crop[0],t.height-crop[1]-crop[3],crop[2],crop[3]);
        var sprite=UnityEngine.Sprite.Create(t,rect,new Vector2(.5f,.5f),100);sprite.name="held/"+file;sprites[key]=sprite;return sprite;
    }
    public void SyncTint(Image owner)
    {if(owner!=null&&bindings.TryGetValue(owner.Pointer,out var b)){b.NativeBody.SetColor(owner.color);b.Arm.SetColor(owner.color);b.BodyDepth.SetColor(owner.color);b.Occlusion.SetColor(owner.color);b.Hand.color=owner.color;b.Shoulder.color=owner.color;}}
    public void Clear(Image owner)
    {
        if(owner==null||!bindings.Remove(owner.Pointer,out var b))return;
        if(!owner.enabled&&b.NativeBody.gameObject.activeSelf)owner.enabled=b.BeforeEnabled;
        if(owner.sprite==b.Applied){owner.sprite=b.Before;owner.overrideSprite=b.BeforeOverride;owner.rectTransform.sizeDelta=b.BeforeSize;}
        b.Arm.gameObject.SetActive(false);b.Hand.gameObject.SetActive(false);b.Shoulder.gameObject.SetActive(false);UnityEngine.Object.Destroy(b.Arm.gameObject);UnityEngine.Object.Destroy(b.Hand.gameObject);UnityEngine.Object.Destroy(b.Shoulder.gameObject);
        b.BodyDepth.gameObject.SetActive(false);b.Occlusion.gameObject.SetActive(false);UnityEngine.Object.Destroy(b.BodyDepth.gameObject);UnityEngine.Object.Destroy(b.Occlusion.gameObject);
        b.NativeBody.gameObject.SetActive(false);UnityEngine.Object.Destroy(b.NativeBody.gameObject);
    }
    public void Dispose()
    {
        foreach(var b in bindings.Values.ToArray())if(b.Owner!=null)Clear(b.Owner);bindings.Clear();
        foreach(var m in meshes.Values)if(m!=null)UnityEngine.Object.Destroy(m);
        foreach(var s in sprites.Values)if(s!=null)UnityEngine.Object.Destroy(s);
        foreach(var t in textures.Values)if(t!=null)UnityEngine.Object.Destroy(t);
        meshes.Clear();sprites.Clear();textures.Clear();
    }
}
