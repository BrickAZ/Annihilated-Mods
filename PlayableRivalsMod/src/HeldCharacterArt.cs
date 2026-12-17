using System.Text.Json;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PlayableRivals;

/// <summary>Both forms use the actual native sprite canvas, including packed-sprite padding.</summary>
public sealed class HeldCharacterArt : IDisposable
{
    public sealed class Layout
    {
        public int Look { get; set; }
        public string State { get; set; }="";
        public float[] Rect { get; set; }=Array.Empty<float>();
        public float[] TextureRect { get; set; }=Array.Empty<float>();
        public float[] TextureOffset { get; set; }=Array.Empty<float>();
        public float[] DisplaySize { get; set; }=Array.Empty<float>();
        public float[] DisplayPivot { get; set; }=new[]{.5f,.5f};
    }
    private sealed class Binding
    {
        public Image Root=null!, Body=null!;
        public Sprite? Before,BeforeOverride,Applied;
        public Vector2 BeforeSize,BeforePivot;
        public bool BeforeEnabled,Predation;
    }
    private readonly HeldNormalArt normal;
    private readonly HeldRegisteredArt predation;
    private readonly Dictionary<string,Layout> layouts;
    private readonly Dictionary<IntPtr,Binding> bindings=new();
    public IReadOnlyList<HeldRegisteredArt.Frame> Frames=>predation.Frames;
    public HeldCharacterArt(Func<string,byte[]>? readAsset=null)
    {
        Func<string,byte[]> read=readAsset??ReadEmbedded;
        normal=new HeldNormalArt(read);predation=new HeldRegisteredArt(read);
        var data=JsonSerializer.Deserialize<List<Layout>>(read("native-sprite-layout.json"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Missing native sprite layout");
        layouts=data.ToDictionary(x=>$"{x.Look}/{x.State}",StringComparer.Ordinal);
        if(layouts.Count!=predation.Frames.Count)throw new InvalidDataException("Native layout coverage mismatch");
    }
    public static byte[] ReadEmbedded(string file)
    {
        var a=typeof(HeldCharacterArt).Assembly;string key="rivals/held/"+file;
        string name=a.GetManifestResourceNames().FirstOrDefault(n=>n.Replace('\\','/')==key)??throw new FileNotFoundException(key);
        using var s=a.GetManifestResourceStream(name)??throw new FileNotFoundException(key);using var m=new MemoryStream();s.CopyTo(m);return m.ToArray();
    }
    public bool ApplyForProtagonist(Image root,int protagonistLook,bool isPredation,string state)=>Apply(root,HeldNormalArt.OtherLook(protagonistLook),isPredation,state);
    public bool Apply(Image root,int bodyLook,bool isPredation,string state)
    {
        if(root==null)return false;state=HeldNormalArt.NormalizeState(state);
        if(!layouts.TryGetValue($"{bodyLook}/{state}",out var l)){Clear(root);return false;}
        if(!bindings.TryGetValue(root.Pointer,out var b))
        {
            var go=new GameObject("HeldNativeCanvasBody",Il2CppType.Of<RectTransform>());go.layer=root.gameObject.layer;go.transform.SetParent(root.rectTransform,false);
            var body=go.AddComponent<Image>();body.raycastTarget=false;body.maskable=root.maskable;
            body.rectTransform.anchorMin=body.rectTransform.anchorMax=new Vector2(0,1);
            body.rectTransform.pivot=new Vector2(.5f,.5f);
            b=new Binding{Root=root,Body=body,Before=root.sprite,BeforeOverride=root.m_OverrideSprite,BeforeSize=root.rectTransform.sizeDelta,BeforePivot=root.rectTransform.pivot,BeforeEnabled=root.enabled,Predation=isPredation};bindings.Add(root.Pointer,b);
        }
        if(b.Predation!=isPredation){normal.Clear(b.Body);predation.Clear(b.Body);b.Predation=isPredation;}
        b.Body.color=root.color;b.Body.material=root.material;
        bool result=isPredation?predation.Apply(b.Body,bodyLook,state):normal.Apply(b.Body,bodyLook,state);
        if(!result){Clear(root);return false;}
        float sx=l.DisplaySize[0]/l.Rect[2],sy=l.DisplaySize[1]/l.Rect[3];
        b.Body.rectTransform.localScale=new Vector3(sx,sy,1);
        float cropTop=l.Rect[3]-l.TextureOffset[1]-l.TextureRect[3];
        b.Body.rectTransform.anchoredPosition=new Vector2((l.TextureOffset[0]+b.Body.rectTransform.sizeDelta.x/2)*sx,-(cropTop+b.Body.rectTransform.sizeDelta.y/2)*sy);
        root.rectTransform.sizeDelta=new Vector2(l.DisplaySize[0],l.DisplaySize[1]);root.rectTransform.pivot=new Vector2(l.DisplayPivot[0],l.DisplayPivot[1]);
        root.sprite=b.Body.sprite;root.overrideSprite=b.Body.overrideSprite;b.Applied=root.sprite;root.enabled=false;
        SyncTint(root);return true;
    }
    public void SyncTint(Image root)
    {
        if(root==null||!bindings.TryGetValue(root.Pointer,out var b))return;
        b.Body.color=root.color;normal.SyncTint(b.Body);predation.SyncTint(b.Body);
    }
    public void Clear(Image root)
    {
        if(root==null||!bindings.Remove(root.Pointer,out var b))return;
        normal.Clear(b.Body);predation.Clear(b.Body);
        bool ownSprite=root.sprite==b.Applied,ownOverride=root.m_OverrideSprite==b.Applied;
        if(ownSprite)root.sprite=b.Before;
        // Clearing our override must reveal a native sprite assigned while Held was bound.
        if(ownOverride)root.overrideSprite=ownSprite?b.BeforeOverride:null;
        if(ownSprite&&ownOverride){root.rectTransform.sizeDelta=b.BeforeSize;root.rectTransform.pivot=b.BeforePivot;}
        root.enabled=b.BeforeEnabled;b.Body.gameObject.SetActive(false);UnityEngine.Object.Destroy(b.Body.gameObject);
    }
    public void Dispose(){foreach(var b in bindings.Values.ToArray())Clear(b.Root);normal.Dispose();predation.Dispose();}
}
