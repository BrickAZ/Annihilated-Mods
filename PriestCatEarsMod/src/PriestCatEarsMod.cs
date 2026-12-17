using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using Il2Cpp;
using UnityEngine;
using LoadOperation = UnityEngine.ResourceManagement.ResourceProviders.BundledAssetProvider.InternalOp;
using UObject = UnityEngine.Object;

[assembly: MelonInfo(typeof(PriestCatEars.Mod), "Annihilated Priest Cat Ears", "0.1.6", "Brick")]
[assembly: MelonGame("DeathKumiai", "Annihilated")]
namespace PriestCatEars;

public sealed class Mod : MelonMod
{
    private static readonly Dictionary<string, Texture2D> cache = new(StringComparer.Ordinal);
    private static readonly Dictionary<int, Sprite> spriteCache = new();
    private static MelonLogger.Instance? log;
    private static EarRaster[]? front, back, individual;
    public override void OnInitializeMelon()
    {
        log = LoggerInstance;
        var catalog = Path.Combine(AppContext.BaseDirectory,"Annihilated_Data/StreamingAssets/aa/catalog.hash");
        if (!File.Exists(catalog) || File.ReadAllText(catalog).Trim() is not ("6d8d095d9b1db94da1068a04d69a0e5f" or "004a514c06f1f4a7563e5f75c24d55e4"))
        {log.Warning("This cat-ear layout requires Steam Build 27471082 or 26845264; keeping original artwork.");return;}
        var method = AccessTools.DeclaredMethod(typeof(LoadOperation), "ActionComplete", new[] { typeof(AsyncOperation) });
        HarmonyInstance.Patch(method, prefix: new HarmonyMethod(typeof(Mod), nameof(Complete)));
        HarmonyInstance.Patch(AccessTools.DeclaredMethod(typeof(BattleCharacterSpriteController),"ApplySpriteAndSize"),prefix:new HarmonyMethod(typeof(Mod),nameof(Battle)){priority=HarmonyLib.Priority.Last});
        log.Msg("Cat ears enabled for Priest dialogue portraits and battle poses.");
    }
    private static void Battle(ref Sprite __1)
    {
        if(__1==null || __1.texture==null) return;
        string name=__1.texture.name;
        if(!name.StartsWith("priest_attack_",StringComparison.Ordinal) || name.Contains("_effect")) return;
        try
        {
            if(!spriteCache.TryGetValue(__1.GetInstanceID(),out var replacement))
            {
                var rect=__1.rect;var pivot=__1.pivot;
                replacement=Sprite.Create(Decorate(__1.texture,name),rect,new Vector2(pivot.x/rect.width,pivot.y/rect.height),__1.pixelsPerUnit,0,SpriteMeshType.FullRect,__1.border,false);
                replacement.name=__1.name;replacement.hideFlags=HideFlags.DontUnloadUnusedAsset;
                spriteCache.Add(__1.GetInstanceID(),replacement);
            }
            __1=replacement;
        }
        catch(Exception ex){log?.Warning("Keeping original Priest battle artwork: " + ex.Message);}
    }
    private static bool Complete(LoadOperation __instance)
    {
        try
        {
            var location = __instance.m_ProvideHandle.Location;
            if (location == null) return true;
            var id = location.InternalId;
            const string prefix = "Assets/Textures/Character/Priest/";
            if (!id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !id.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return true;
            string name = id[prefix.Length..^4];
            var request = __instance.m_RequestOperation;
            if (request == null || !request.isDone) return true;
            var original = request.asset?.TryCast<Texture2D>();
            if (original == null || __instance.m_ProvideHandle.Type.FullName != "UnityEngine.Texture2D") return true;
            __instance.m_Result = Decorate(original, name);
        }
        catch (Exception ex) { log?.Warning("Keeping original Priest artwork: " + ex.Message); return true; }
        __instance.CompleteOperation();
        return false;
    }
    private static Texture2D Decorate(Texture2D original, string name)
    {
        if (cache.TryGetValue(name, out var cached)) return cached;
        var placements = name.EndsWith("glowTex",StringComparison.OrdinalIgnoreCase)
            ? Array.Empty<EarPlacement>() : EarLayout.For(name, original.width, original.height);
        int padding=EarLayout.TopPadding(name,original.width,original.height);
        int outputHeight=original.height+padding;
        var old = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(original.width, original.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var tex = new Texture2D(original.width, outputHeight, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(original,rt);
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0,0,original.width,original.height),0,0);
            var pixels = ToTopOrigin(tex.GetPixels32().ToArray(), original.width, outputHeight);
            if(padding>0) Array.Clear(pixels,0,padding*original.width);
            float shade = name.EndsWith("_shadow", StringComparison.OrdinalIgnoreCase) ? 0.06f : 1;
            foreach (var placement in placements)
            {
                var ears = placement.Individual
                    ? individual ??= new[]{LoadEars("front-left.png",true)[0],LoadEars("front-right-soft.png",true)[0]}
                    : placement.Rear ? back ??= LoadEars("cat-ears-back.png") : front ??= LoadEars("cat-ears.png");
                ears[placement.Right ? 1 : 0].DrawAttached(pixels,original.width,outputHeight,placement,shade);
            }
            tex.SetPixels32(ToBottomOrigin(pixels,original.width,outputHeight));
            tex.Apply(false,true);
            tex.name = "CatEars/" + name;
            tex.filterMode = original.filterMode;
            tex.wrapMode = original.wrapMode;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            cache.Add(name,tex);
            log?.Msg($"Cat ears loaded: {name} ({original.width}x{outputHeight}, top margin {padding})");
            return tex;
        }
        catch { UObject.Destroy(tex); throw; }
        finally { RenderTexture.active = old; RenderTexture.ReleaseTemporary(rt); }
    }
    private static EarRaster[] LoadEars(string resource,bool wholeImage=false)
    {
        using var stream=typeof(Mod).Assembly.GetManifestResourceStream(resource)!;
        using var memory=new MemoryStream(); stream.CopyTo(memory);
        var image=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            if (!ImageConversion.LoadImage(image,memory.ToArray(),false)) throw new InvalidDataException(resource);
            var pixels=ToTopOrigin(image.GetPixels32().ToArray(),image.width,image.height);
            return wholeImage
                ? new[]{new EarRaster(pixels,image.width,image.height,null)}
                : new[]{new EarRaster(pixels,image.width,image.height,false),new EarRaster(pixels,image.width,image.height,true)};
        }
        finally { UObject.Destroy(image); }
    }
    private static int[] ToTopOrigin(Color32[] pixels,int width,int height)
    {
        var packed=new int[pixels.Length];
        for(int y=0;y<height;y++) for(int x=0;x<width;x++)
        {
            var p=pixels[(height-1-y)*width+x];
            packed[y*width+x]=(p.a<<24)|(p.r<<16)|(p.g<<8)|p.b;
        }
        return packed;
    }
    private static Color32[] ToBottomOrigin(int[] pixels,int width,int height)
    {
        var result=new Color32[pixels.Length];
        for(int y=0;y<height;y++) for(int x=0;x<width;x++)
        {
            uint p=(uint)pixels[y*width+x];
            result[(height-1-y)*width+x]=new Color32((byte)(p>>16),(byte)(p>>8),(byte)p,(byte)(p>>24));
        }
        return result;
    }
}
