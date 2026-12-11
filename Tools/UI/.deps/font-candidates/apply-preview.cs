string family=UnityEditor.SessionState.GetString("Svin.FontPreview", "oswald");
var source=UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/_FontPreview/"+family+"-Regular.ttf");
string assetName="PREVIEW "+family;
var font=Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>().FirstOrDefault(f=>f.name==assetName);
if(font==null){font=TMPro.TMP_FontAsset.CreateFontAsset(source);font.name=assetName;font.isMultiAtlasTexturesEnabled=true;}
string glyphs="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyzАБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя0123456789%:., —/{}'";
font.TryAddCharacters(glyphs,out string missing);
var layout=UnityEngine.Object.FindAnyObjectByType<ProjectSvinMenuLayout>(FindObjectsInactive.Include);
int count=0;
foreach(var label in layout.GetComponentsInChildren<TMPro.TMP_Text>(true))
{
 var style=label.GetComponent<ProjectSvinElement>();
 var role=style!=null?style.fontRole:ProjectSvinFontRole.Auto;
 if(role==ProjectSvinFontRole.Auto)role=ProjectSvinElement.RoleFor(label);
 if(role!=ProjectSvinFontRole.Body && role!=ProjectSvinFontRole.Input)continue;
 if(style==null)style=label.gameObject.AddComponent<ProjectSvinElement>();
 style.useThemeFont=false;label.font=font;label.ForceMeshUpdate(true);count++;
}
return new{family,labels=count,missing,font=font.name};
