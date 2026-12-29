import bpy,sys,re,math,glob,json
import numpy as np
from mathutils import Quaternion as Q, Vector as V, Matrix
S,A,PNG=sys.argv[sys.argv.index('--')+1:][:3]
ROOT=1.1458334
def yaw(d): return Q((0,1,0),math.radians(d))
def roll(d): return Q((0,0,1),math.radians(d))
# 음식: 정면에서 본 긴 변 (유닛), 자세들
SPEC=dict(Potato=(4.2,[yaw(-10),yaw(22),yaw(168)]),Onion=(4.1,[yaw(0),yaw(-20),yaw(18)]),Mushroom=(3.6,[yaw(6),yaw(-24),yaw(158)]),
 Tofu=(4.0,[yaw(-18),yaw(6),yaw(24)]),Chili=(3.8,[yaw(-10),yaw(16),yaw(172)]),Corn=(4.6,[('lie',90,12),('lie',-90,-10),('lie',90,-26)]))
def obj(p):
    v=[];vt=[];f=[]
    for l in open(p):
        w=l.split()
        if not w: continue
        if w[0]=='v': v.append([-float(w[1]),float(w[2]),float(w[3])])
        elif w[0]=='vt': vt.append((float(w[1]),float(w[2])))
        elif w[0]=='f':
            k=[int(x.split('/')[0])-1 for x in w[1:]]; u=[int(x.split('/')[1])-1 for x in w[1:]]; f.append((k,u))
    return np.array(v),vt,f
def settle(v,q):
    # 누운 옥수수: 무게중심 아래의 받침면이 바닥에 닿도록 살짝 돌린다
    import bmesh
    bm=bmesh.new(); [bm.verts.new(p) for p in v]; bmesh.ops.convex_hull(bm,input=list(bm.verts)); bm.normal_update()
    c=V(np.array(v).mean(0)); c=V((0,c.y,0)); best=None; down=q.inverted()@V((0,-1,0))
    for f in bm.faces:
        n=f.normal
        if n.dot(f.calc_center_median()-c)<0: n=-n
        p=c+n*((f.verts[0].co-c).dot(n)); vs=[x.co for x in f.verts]
        s=[(vs[(i+1)%len(vs)]-vs[i]).cross(p-vs[i]).dot(n) for i in range(len(vs))]
        if min(s)<-1e-6 and max(s)>1e-6: continue
        if best is None or n.dot(down)>best[0]: best=(n.dot(down),n.copy())
    n=q@best[1]; return n.rotation_difference(V((0,-1,0)))@q
def outline(P,F,tol=.035):
    g=40; lo=P.min(0)-.1; W=int((np.ptp(P[:,0])+.2)*g)+3; H=int((np.ptp(P[:,1])+.2)*g)+3; m=np.zeros((H,W),bool)
    X,Y=np.meshgrid(lo[0]+(np.arange(W)+.5)/g,lo[1]+(np.arange(H)+.5)/g)
    for k,_ in F:
        for a in range(1,len(k)-1):
            t=P[[k[0],k[a],k[a+1]],:2]; e=[(t[(i+1)%3,0]-t[i,0])*(Y-t[i,1])-(t[(i+1)%3,1]-t[i,1])*(X-t[i,0]) for i in range(3)]
            m|=((e[0]>=0)&(e[1]>=0)&(e[2]>=0))|((e[0]<=0)&(e[1]<=0)&(e[2]<=0))
    d=m.copy(); d[1:]|=m[:-1]; d[:-1]|=m[1:]; d[:,1:]|=m[:,:-1]; d[:,:-1]|=m[:,1:]; m=d   # 작은 틈을 메운다
    # 바깥 테두리를 따라 걷는다 (칸의 모서리 기준)
    edges={}
    for y in range(H):
        for x in range(W):
            if not m[y,x]: continue
            if not m[y-1,x]: edges.setdefault((x,y),[]).append((x+1,y))
            if not m[y,x+1]: edges.setdefault((x+1,y),[]).append((x+1,y+1))
            if not m[y+1,x]: edges.setdefault((x+1,y+1),[]).append((x,y+1))
            if not m[y,x-1]: edges.setdefault((x,y+1),[]).append((x,y))
    loops=[]
    while edges:
        s=next(iter(edges)); c=s; L=[]
        while c in edges:
            L.append(c); n=edges[c].pop()
            if not edges[c]: del edges[c]
            c=n
        loops.append(L)
    ar=lambda L:abs(sum(a[0]*b[1]-b[0]*a[1] for a,b in zip(L,L[1:]+L[:1])))
    L=max(loops,key=ar); L=np.array(L,float)/g+lo[:2]
    def rdp(p):
        if len(p)<3: return p
        a,b=p[0],p[-1]; d=b-a; n=np.hypot(*d); r=np.abs(d[0]*(p[:,1]-a[1])-d[1]*(p[:,0]-a[0]))/n if n>1e-9 else np.hypot(*(p-a).T)
        i=int(r.argmax())
        return np.array([a,b]) if r[i]<tol else np.vstack([rdp(p[:i+1])[:-1],rdp(p[i:])])
    i=int(np.hypot(*(L-L[0]).T).argmax()); o=np.vstack([rdp(L[:i+1])[:-1],rdp(np.vstack([L[i:],L[:1]]))[:-1]])
    return np.clip(o,P.min(0)[:2],P.max(0)[:2])
hx=lambda a:'%.6g'%(round(float(a),6)+0); vec=lambda p,k='xyzw':'{'+', '.join(f'{c}: {hx(a)}' for c,a in zip(k,p))+'}'
show=[]
for id,(size,rots) in SPEC.items():
    v,vt,F=obj(f'{S}/m/{id}/{id}_PS1.obj'); ps=[]; s=None
    for r in rots:
        if isinstance(r,tuple): r=yaw(r[2])@settle(v,roll(r[1]))
        R=np.array(r.to_matrix()); w=v@R.T
        if s is None: s=size/ROOT/max(np.ptp(w[:,0]),np.ptp(w[:,1]))
        w=w*s; lo,hi=w.min(0),w.max(0); pos=np.array([-(lo[0]+hi[0])/2,-(lo[1]+hi[1])/2,.05-lo[2]]); w=w+pos
        ol=outline(w,F); ps.append((pos,r,s,(w.min(0)+w.max(0))/2,hi-lo,ol)); show.append((id,w*ROOT,vt,F,f'{S}/m/{id}/{id}_PS1_Tex.png',ol*ROOT))
        print('POSE',id,[round(float(x)*ROOT,2) for x in hi-lo],len(ol))
    p=f'{A}/JCY/3 Model/Food_PS1/{id}/Food_{id}_JCY.prefab'; t=open(p,encoding='utf8',newline='').read().replace('\r\n','\n')
    pos,r,s,c,sz,ol=ps[0]; q=lambda r:vec((r.x,r.y,r.z,r.w))
    i=t.index('  m_Name: Model'); j=t.index('--- !u!4',i); k=t.index('--- !u!33',j); b=t[j:k]
    b=re.sub(r'm_LocalRotation: .*',lambda _:'m_LocalRotation: '+q(r),b); b=re.sub(r'm_LocalPosition: .*',lambda _:'m_LocalPosition: '+vec(pos),b); b=re.sub(r'm_LocalScale: .*',lambda _:'m_LocalScale: '+vec((s,s,s)),b); t=t[:j]+b+t[k:]
    t,n=re.subn(r'    m_Paths:\n(?:    - - .*\n)(?:      - .*\n)+',lambda _:'    m_Paths:\n'+''.join(('    - - ' if a==0 else '      - ')+vec(o)+'\n' for a,o in enumerate(ol)),t); assert n==1
    a,b=t.index('  poses:\n'),t.index('  chosen: -1')
    t=t[:a]+'  poses:\n'+''.join(f'  - position: {vec(pos)}\n    rotation: {q(r)}\n    scale: {vec((s,s,s))}\n    center: {vec(c)}\n    size: {vec(sz)}\n    outline:\n'+''.join(f'    - {vec(o)}\n' for o in ol) for pos,r,s,c,sz,ol in ps)+t[b:]
    open(p,'w',encoding='utf8',newline='').write(t.replace('\n','\r\n'))
# 기존 음식도 같은 배율로 옆에 세운다
def existing(id,p):
    t=open(p,encoding='utf8').read().replace('\r\n','\n'); rs=float(re.search(r'--- !u!4 &1000000000000000002\n.*?m_LocalScale: \{x: ([\d.]+)',t,re.S)[1])
    m=re.search(r'- position: \{x: (\S+), y: (\S+), z: (\S+)\}\n    rotation: \{x: (\S+), y: (\S+), z: (\S+), w: (\S+)\}\n    scale: \{x: (\S+),',t); a=[float(x) for x in m.groups()]
    v,vt,F=obj(f'{A}/KTH/Models/Food_PS1/{id}/{id}_PS1.obj'); w=(v*a[7])@np.array(Q((a[6],a[3],a[4],a[5])).to_matrix()).T+a[:3]
    show.append((id,w*rs,vt,F,f'{A}/KTH/Models/Food_PS1/{id}/{id}_PS1_Tex.png',None))
for i in('Carrot','Tomato','Cabbage','Broccoli','Pineapple'): existing(i,f'{A}/KTH/Prefabs/Food/KTH_Food_{i}.prefab')
existing('Tuna',f'{A}/HTY/Food_HTY/Prefabs_HTY/Food_Tuna_HTY.prefab')
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; mats={}
for n,(id,w,vt,F,tex,ol) in enumerate(show):
    x=(n%6)*5.6; y=-(n//6)*4.6; w=w-[0,w[:,1].min(),0]
    me=bpy.data.meshes.new(id); me.from_pydata([(p[0]+x,p[2],p[1]+y) for p in w],[],[k for k,_ in F]); ul=me.uv_layers.new().data; j=0
    for _,u in F:
        for a in u: ul[j].uv=vt[a]; j+=1
    if tex not in mats:
        mt=bpy.data.materials.new(id); mt.use_nodes=True; nt=mt.node_tree; ti=nt.nodes.new('ShaderNodeTexImage'); ti.image=bpy.data.images.load(tex); ti.interpolation='Closest'; nt.nodes['Principled BSDF'].inputs['Roughness'].default_value=.9; nt.links.new(ti.outputs[0],nt.nodes['Principled BSDF'].inputs[0]); mats[tex]=mt
    me.materials.append(mats[tex]); sc.collection.objects.link(bpy.data.objects.new(id,me))
    if ol is not None:
        cu=bpy.data.curves.new('o','CURVE'); cu.dimensions='3D'; cu.bevel_depth=.02; sp=cu.splines.new('POLY'); sp.points.add(len(ol)-1); m0=ol[:,1].min()
        for a,o in enumerate(ol): sp.points[a].co=(o[0]+x,-1.5,o[1]-m0+y,1)
        sp.use_cyclic_u=True; mt=bpy.data.materials.get('line') or bpy.data.materials.new('line'); mt.diffuse_color=(1,0,1,1); mt.use_nodes=True; mt.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(1,0,1,1); mt.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=1; cu.materials.append(mt); sc.collection.objects.link(bpy.data.objects.new('o',cu))
for y in range((len(show)+5)//6):
    me=bpy.data.meshes.new('s'); Y=-y*4.6; me.from_pydata([(-3,-.0,Y),(31,-.0,Y),(31,6,Y),(-3,6,Y)],[],[(0,1,2,3)]); sc.collection.objects.link(bpy.data.objects.new('s',me))
sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.view_settings.view_transform='Standard'; w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.65,.75,.82,1); w.node_tree.nodes['Background'].inputs[1].default_value=.8
su=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); su.data.energy=2; su.rotation_euler=(.9,0,-.4); sc.collection.objects.link(su)
c=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(c); sc.camera=c; c.data.type='ORTHO'; c.data.ortho_scale=34; c.location=(14,-30,-4.6+0); c.rotation_euler=(math.pi/2,0,0); sc.render.resolution_x=2000; sc.render.resolution_y=1120; sc.render.filepath=PNG; bpy.ops.render.render(write_still=True)
