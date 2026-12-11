
import bpy, hashlib, json
from pathlib import Path
root=Path.cwd()
def signatures(path):
 bpy.ops.wm.open_mainfile(filepath=str(path))
 scene=bpy.data.scenes['02_Modular_Master']
 out={}
 for key in ['Hair__Mohawk','Hair__Dreads','Hair__Pompadour']:
  slot=scene.objects[key]
  meshes=[o for o in slot.children_recursive if o.type=='MESH']
  values=[([tuple(round(v,6) for v in p.co) for p in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons]) for o in meshes]
  out[key]=hashlib.sha256(repr(values).encode()).hexdigest()
 return out
old=signatures(root/'Tools/UI/.deps/customization-refine/before.blend')
new=signatures(root/'ArtSource/Pigs/v3/Svinki_Modular_Pigs_v3.blend')
assert old==new,(old,new)
(root/'ArtSource/Pigs/v3/preserved-hair-validation.json').write_text(json.dumps({'geometry_unchanged':True,'slots':new},indent=2)+'\\n')
print('Approved hair geometry unchanged: Mohawk, Dreads, Pompadour')
