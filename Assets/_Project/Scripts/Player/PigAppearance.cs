using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct PigFace
{
    public int eyes, brows, mustache, glassesStyle, skinColor, pattern, hairColor, patternColor, tattoo;
    public bool beard, earPiercing, browPiercing, nosePiercing;
    public int hairStyle, hairAccentColor, hairTipColor, tattooPlacement;
    public const int EyesCount=3, BrowsCount=6, MustacheCount=5, GlassesCount=10, HairCount=12;
    public const int ColorCount=12, SkinColorCount=12, PatternCount=6, TattooCount=6, PlacementCount=4;
    public bool glasses { get=>glassesStyle!=0; set=>glassesStyle=value?Mathf.Max(1,glassesStyle):0; }
    public bool mohawk { get=>hairStyle==1; set=>hairStyle=value?1:0; }
    private static long Bits(int value,int maximum,int shift)=>((long)Mathf.Clamp(value,0,maximum))<<shift;
    // The menu order changes when frames are retired. Saved outfits still use the original IDs.
    private static readonly int[] GlassesStorageIds = { 0, 1, 2, 4, 5, 6, 7, 8, 9, 12 };
    private int StoredGlassesStyle => GlassesStorageIds[Mathf.Clamp(glassesStyle,0,GlassesCount-1)];
    private static int DecodeGlassesStyle(int stored) =>
        Mathf.Max(0, Array.IndexOf(GlassesStorageIds,Mathf.Min(stored,GlassesStorageIds[GlassesCount-1])));
    // Low 30 bits retain v1/v2 fields. Extra choices occupy named, non-overlapping high bits.
    public long Encode()
    {
        int storedFrame = StoredGlassesStyle;
        int frameBits = Mathf.Max(0,storedFrame-1);
        return Bits(eyes&1,1,0)|Bits(brows&3,3,1)|Bits(mustache&3,3,3)|
            (storedFrame>0?32L:0)|(beard?64L:0)|(earPiercing?128L:0)|(browPiercing?256L:0)|
            Bits(frameBits&7,7,9)|(mohawk?1L<<12:0)|(nosePiercing?1L<<13:0)|
            Bits(skinColor&7,7,14)|Bits(pattern,PatternCount-1,17)|Bits(hairColor&7,7,20)|
            Bits(patternColor&7,7,23)|Bits(tattoo,TattooCount-1,26)|Bits(skinColor>>3,1,29)|
            Bits(frameBits>>3,1,30)|Bits(eyes>>1,1,31)|Bits(brows>>2,1,32)|
            Bits(mustache>>2,1,33)|Bits(hairStyle>1?hairStyle:0,HairCount-1,34)|
            Bits(hairAccentColor&7,7,38)|Bits(hairTipColor&7,7,41)|Bits(tattooPlacement,PlacementCount-1,44)|Bits(hairColor>>3,1,46)|Bits(patternColor>>3,1,47)|Bits(hairAccentColor>>3,1,48)|Bits(hairTipColor>>3,1,49);
    }
    public static PigFace Decode(long value)
    {
        int Read(int shift,int mask)=>(int)(value>>shift)&mask;
        int hair=Read(34,15);
        return new PigFace {
            eyes=Mathf.Min(Read(0,1)|(Read(31,1)<<1),EyesCount-1), brows=Mathf.Min(Read(1,3)|(Read(32,1)<<2),BrowsCount-1),
            mustache=Mathf.Min(Read(3,3)|(Read(33,1)<<2),MustacheCount-1),
            glassesStyle=(value&32)==0?0:DecodeGlassesStyle((Read(9,7)|(Read(30,1)<<3))+1),
            beard=(value&64)!=0,earPiercing=(value&128)!=0,browPiercing=(value&256)!=0,nosePiercing=(value&(1L<<13))!=0,
            hairStyle=hair==0?((value&(1L<<12))!=0?1:0):Mathf.Min(hair,HairCount-1),
            skinColor=Mathf.Min(Read(14,7)|(Read(29,1)<<3),SkinColorCount-1),pattern=Mathf.Min(Read(17,7),PatternCount-1),
            hairColor=Mathf.Min(Read(20,7)|(Read(46,1)<<3),ColorCount-1),patternColor=Mathf.Min(Read(23,7)|(Read(47,1)<<3),ColorCount-1),tattoo=Mathf.Min(Read(26,7),TattooCount-1),
            hairAccentColor=Mathf.Min(Read(38,7)|(Read(48,1)<<3),ColorCount-1),hairTipColor=Mathf.Min(Read(41,7)|(Read(49,1)<<3),ColorCount-1),tattooPlacement=Read(44,3) };
    }
    public static long Sanitize(long value)=>Decode(Math.Max(0,value)&((1L<<50)-1)).Encode();
    public static PigFace Preset(int index)=>index==0?new PigFace{brows=1,glasses=true,mustache=1}:
        index==1?new PigFace{beard=true,mustache=2}:new PigFace{eyes=1,brows=2,earPiercing=true,browPiercing=true};
    public static long Selected=>long.TryParse(PlayerPrefs.GetString("svinki.pig.face.v3",""),out long value)?
        Sanitize(value):Sanitize(PlayerPrefs.GetInt("svinki.pig.face.v1",(int)Preset(0).Encode()));
    public static void SaveSelection(long value)
    {
        PlayerPrefs.SetString("svinki.pig.face.v3",Sanitize(value).ToString(System.Globalization.CultureInfo.InvariantCulture));
        PlayerPrefs.Save();
    }
}

/// <summary>Independent accessories on a shared pig rig; no mesh is rebuilt when a face changes.</summary>
[DisallowMultipleComponent]
public sealed class PigAppearance : MonoBehaviour
{
    private const int CharcoalSkinColor = 11;
    private static readonly Color CharcoalSnout = Hex("505458");
    private static readonly Color CharcoalEar = Hex("626268");
    private static readonly Color CharcoalBrow = Hex("414247");

    [SerializeField] private Transform modelRoot;
    [SerializeField] private long faceCode = 42;
    private readonly List<(string name, GameObject part)> options = new List<(string, GameObject)>();
    private readonly List<Renderer> coloredParts = new List<Renderer>();
    private readonly HashSet<Transform> headwear = new HashSet<Transform>();
    private bool hairCovered;
    private MaterialPropertyBlock colors;
    public static readonly string[] GlassesOptions = { "", "Round", "Square", "Aviator", "SunRound", "SunSquare", "Heart", "GiantRound", "Pixel", "Spiked" };
    public static readonly string[] EyesNames={"open","squinting","bulging"};
    public static readonly string[] BrowsNames={"relaxed","raised","cheeky","unibrow","bushy","angry"};
    public static readonly string[] HairNames={"none","mohawk","curtains","ponytail","barcode","bowl cut","emo fringe","bob","dreadlocks","pompadour","leopard buzz","long hair"};
    public static readonly string[] HairOptions={"","Mohawk","Curtains","Ponytail","Barcode","Bowl","Emo","SplitBob","Dreads","Pompadour","LeopardBuzz","Long"};
    public static readonly int[] HairColorSlots={0,1,1,1,1,1,1,1,1,1,1,1};
    public static readonly string[] GlassesNames={"none","round","square","aviator","round sunglasses","square sunglasses","hearts","giant round","pixel shades","spiked sunglasses"};
    public static readonly string[] MustacheNames={"none","curled","straight","very bushy","long curled"};
    public static readonly string[] PlacementNames={"arm","shoulder blade","leg","back"};
    public static readonly string[] ColorNames = { "pink", "cream", "chocolate", "grey", "mint", "blue", "lavender", "coral", "ivory", "sand", "cinnamon", "charcoal" };
    public static readonly string[] HairColorNames = { "brown", "black", "blond", "white", "mint", "blue", "purple", "magenta", "copper", "red", "teal", "navy" };
    public static readonly string[] PatternNames = { "solid", "spots", "stripes", "leopard", "checkered", "stars" };
    public static readonly string[] TattooNames = { "none", "heart", "star", "dog", "tree", "dagger" };
    public static readonly Color[] SkinColors = {
        Hex("ECA4B6"), Hex("F0D8B9"), Hex("8D604B"), Hex("9A9DA8"), Hex("9BC7AD"), Hex("9BBADB"), Hex("BBA9CF"), Hex("E6A28C"), Hex("F3ECDB"), Hex("C4AB90"), Hex("AC7659"), Hex("585259") };
    public static readonly Color[] HairColors = {
        Hex("503C32"), Hex("383333"), Hex("D8BE8D"), Hex("EDE8DF"), Hex("ADC9B6"), Hex("A5BCD5"), Hex("B9A3CB"), Hex("D6A5BA"), Hex("D8894B"), Hex("D95E72"), Hex("64AA9D"), Hex("354F86") };
    private static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
    public long FaceCode => faceCode;
    public Transform ModelRoot => modelRoot != null ? modelRoot : transform;

    // The clothing art export names the individual meshes instead of the original option groups.
    public static string OptionName(string partName)
    {
        if (partName.Contains("__")) return partName;
        if (partName.StartsWith("Glasses_", StringComparison.Ordinal) ||
            partName.StartsWith("Mustache_", StringComparison.Ordinal))
            return partName.Insert(partName.IndexOf('_'), "_");

        return partName switch
        {
            "Eye_Open_-1" or "Eye_Open_1" => "Eyes__Open",
            "Eye_Squint_-1" or "Eye_Squint_1" => "Eyes__Squint",
            "Eyes_Bulging" => "Eyes__Bulging",
            "Brow_Neutral_-1" or "Brow_Neutral_1" => "Brows__Neutral",
            "Brow_Raised_-1" or "Brow_Raised_1" => "Brows__Raised",
            "Brow_Confident_-1" or "Brow_Confident_1" => "Brows__Confident",
            "Unibrow" => "Brows__Unibrow",
            "Brows_Thick" => "Brows__Thick",
            "Brows_Angry" => "Brows__Angry",
            "Beard_Goatee" => "Beard__Goatee",
            "Piercing_EarHoop" => "EarPiercing__Hoop",
            "Piercing_BrowBar" => "BrowPiercing__Bar",
            "Piercing_Septum" => "NosePiercing__Septum",
            "Hair_Mohawk" => "Hair__Mohawk",
            "Curtains_One_Volume" => "Hair__Curtains",
            "Hair_Ponytail" => "Hair__Ponytail",
            "Barcode_Short_One_Volume" => "Hair__Barcode",
            "Bowl_Cap" => "Hair__Bowl",
            "Emo_Wrapped_Right_One_Volume" => "Hair__Emo",
            "Bob_One_Continuous_Volume" => "Hair__SplitBob",
            "Hair_Dreads" => "Hair__Dreads",
            "Hair_Pompadour" => "Hair__Pompadour",
            "Leopard_Raised_One_Surface" => "Hair__LeopardBuzz",
            _ => null
        };
    }

    private void Awake() => Apply(faceCode);
    public void Bind(Transform model) { modelRoot = model; options.Clear(); coloredParts.Clear(); Apply(faceCode); }

    public void CoverHairWith(Transform garment)
    {
        headwear.Add(garment);
        RefreshHeadwear();
    }

    private void LateUpdate()
    {
        if (headwear.Count != 0) RefreshHeadwear();
    }

    private void RefreshHeadwear()
    {
        headwear.RemoveWhere(part => part == null);
        bool covered = false;
        foreach (var garment in headwear)
            if (garment.gameObject.activeSelf) { covered = true; break; }
        if (covered == hairCovered) return;
        hairCovered = covered;
        int style = PigFace.Decode(faceCode).hairStyle;
        string shown = style > 0 && !covered ? "Hair__" + HairOptions[style] : null;
        foreach (var (name, part) in options)
            if (name.StartsWith("Hair__", StringComparison.Ordinal)) part.SetActive(name == shown);
    }

    public void Apply(long value)
    {
        if (headwear.Count != 0) RefreshHeadwear();
        long next = PigFace.Sanitize(value);
        if (options.Count > 0 && next == faceCode) return;
        faceCode = next;
        if (options.Count == 0)
        {
            foreach (Transform part in ModelRoot.GetComponentsInChildren<Transform>(true))
            {
                string name = OptionName(part.name);
                if (name != null) options.Add((name, part.gameObject));
            }
            coloredParts.AddRange(ModelRoot.GetComponentsInChildren<Renderer>(true));
        }
        PigFace face = PigFace.Decode(faceCode);
        string eyes = "Eyes__" + new[]{"Open","Squint","Bulging"}[face.eyes];
        string brows = "Brows__" + new[]{"Neutral","Raised","Confident","Unibrow","Thick","Angry"}[face.brows];
        foreach (var (name, part) in options)
        {
            bool visible = name == eyes || name == brows || face.glasses && name == "Glasses__" + GlassesOptions[face.glassesStyle] ||
                name == "Mustache__Curled" && face.mustache == 1 || name == "Mustache__Classic" && face.mustache == 2 ||
                name == "Mustache__Bushy" && face.mustache == 3 || name == "Mustache__LongCurled" && face.mustache == 4 ||
                name == "Beard__Goatee" && face.beard || name == "EarPiercing__Hoop" && face.earPiercing ||
                name == "BrowPiercing__Bar" && face.browPiercing || !hairCovered && face.hairStyle > 0 && name == "Hair__" + HairOptions[face.hairStyle] ||
                name == "NosePiercing__Septum" && face.nosePiercing;
            part.SetActive(visible);
        }
        ApplyColors(face);
    }

    private void ApplyColors(PigFace face)
    {
        if (colors == null) colors = new MaterialPropertyBlock();
        bool charcoal = face.skinColor == CharcoalSkinColor;
        foreach (Renderer part in coloredParts)
        {
            Material[] materials = part.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null) continue;
                string name = material.name;
                bool skin = name.StartsWith("Pig_Skin", StringComparison.Ordinal);
                bool ear = name.StartsWith("Pig_InnerEar", StringComparison.Ordinal);
                bool snout = name.StartsWith("Pig_Snout", StringComparison.Ordinal);
                bool hair = name.StartsWith("Pig_FacialHair", StringComparison.Ordinal) || name.StartsWith("Pig_Hair",StringComparison.Ordinal);
                bool brow = name.StartsWith("Pig_Brow_Sculpted", StringComparison.Ordinal);
                bool paintedDetail = name.StartsWith("Pig_Painted_Atlas", StringComparison.Ordinal);
                if (!skin && !ear && !snout && !hair && !brow && !paintedDetail) continue;
                part.GetPropertyBlock(colors, i);
                if (brow || paintedDetail)
                {
                    if (brow) colors.SetColor("_BaseColor", charcoal ? CharcoalBrow : material.GetColor("_BaseColor"));
                    if (paintedDetail) colors.SetFloat("_MuteWarmPigment", charcoal ? 1f : 0f);
                    part.SetPropertyBlock(colors, i);
                    continue;
                }
                Color color = hair ? HairColors[face.hairColor] : SkinColors[face.skinColor];
                if (ear) color = charcoal ? CharcoalEar : Color.Lerp(color, Hex("D99A9E"), .28f);
                if (snout) color = charcoal ? CharcoalSnout : Color.Lerp(color, Hex("DCA4A8"), .20f);
                color.a = 1;
                colors.SetColor("_BaseColor", color);
                colors.SetColor("_Color", color);
                colors.SetFloat("_MuteWarmPigment", charcoal && (skin || ear || snout) ? 1f : 0f);
                colors.SetColor("_PatternColor", HairColors[face.patternColor]);
                colors.SetFloat("_Pattern", skin ? face.pattern : 0);
                colors.SetFloat("_Tattoo", skin ? face.tattoo : 0);
                colors.SetFloat("_TattooPlacement",face.tattooPlacement);
                part.SetPropertyBlock(colors, i);
            }
        }
    }
}
