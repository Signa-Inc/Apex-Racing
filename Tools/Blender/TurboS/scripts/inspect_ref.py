import bpy, numpy as np,os
from mathutils import Matrix
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath('ref/original.glb'))
obs=[o for o in bpy.context.scene.objects if o.type=='MESH']
def coords(o):
    a=np.empty(3*len(o.data.vertices),'f')
    o.data.vertices.foreach_get('co',a)
    m=np.array(o.matrix_world)
    return (a.reshape(-1,3)@m[:3,:3].T+m[:3,3])
arr=[coords(o) for o in obs]
for i,(o,a) in enumerate(zip(obs,arr)):
 print('ID',i,o.name[:35],o.data.materials[0].name if len(o.data.materials) else '-',len(a),*np.round(np.r_[a.min(0),a.max(0)]*1000).astype(int))
