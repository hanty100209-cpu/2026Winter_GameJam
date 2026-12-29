import bpy,sys,os,math,json
import numpy as np
from mathutils import Vector as V, Matrix, Euler, noise
OUT,PREV,PS1=sys.argv[sys.argv.index('--')+1:][:3]
T=128; rng=np.random.default_rng(7); info={}
def hx(h): return np.array([int(h[i:i+2],16) for i in(0,2,4)],float)
class M:
    def __init__(s,name): s.name=name; s.v=[]; s.f=[]; s.tex=np.zeros((T,T,3)); s.tex[:]=hx('808080')
    def paint(s,r,fn,grain=7):
        x,y,w,h=r; U,W=np.meshgrid((np.arange(w)+.5)/w,(np.arange(h)+.5)/h)
        c=fn(U,W); n=rng.normal(0,grain,(h,w,1))
        n+=np.kron(rng.normal(0,grain*.7,((h+3)//4,(w+3)//4)),np.ones((4,4)))[:h,:w,None]
        s.tex[y:y+h,x:x+w]=c+n
    def uv(s,r,u,v): x,y,w,h=r; return ((x+1+u*(w-2))/T,(y+1+v*(h-2))/T)
    def face(s,idx,uvs,smooth=True,part=0): s.f.append((tuple(idx),tuple(uvs),smooth,part))
    def grid(s,P,r,closed=True,part=0,double=False,smooth=True):
        # P[j][i]: 아래에서 위로 j, 바깥에서 봐서 오른쪽으로 i
        b=len(s.v); n=len(P[0]); s.v+= [tuple(p) for row in P for p in row]
        def go(rev):
            for j in range(len(P)-1):
                for i in range(n if closed else n-1):
                    k=(i+1)%n; ids=[b+j*n+i,b+j*n+k,b+(j+1)*n+k,b+(j+1)*n+i]
                    q=[(i,j),(i+1,j),(i+1,j+1),(i,j+1)]; m=n if closed else n-1
                    uv=[s.uv(r,a/m,c/(len(P)-1)) for a,c in q]
                    # 한 점으로 모이는 줄은 삼각형으로
                    keep=[t for t in range(4) if (V(s.v[ids[t]])-V(s.v[ids[t-1]])).length>1e-6]
                    if len(keep)<3: continue
                    ii=[ids[t] for t in keep]; uu=[uv[t] for t in keep]
                    if rev: ii.reverse(); uu.reverse()
                    s.face(ii,uu,smooth,(part,rev))
        go(False)
        if double: go(True)
def tr(P,m): return [[m@V(p) for p in row] for row in P]
def rev(prof,n,a0=0): return [[(r*math.cos(a0+math.tau*i/n),r*math.sin(a0+math.tau*i/n),z) for i in range(n)] for r,z in prof]
def tube(pts,rad,n):
    R=[]
    for j,p in enumerate(pts):
        d=(V(pts[min(j+1,len(pts)-1)])-V(pts[max(j-1,0)])).normalized()
        a=d.cross(V((0,1,0)) if abs(d.y)<.9 else V((1,0,0))).normalized(); b=d.cross(a)
        R.append([V(p)+rad[j]*(math.cos(math.tau*i/n)*a+math.sin(math.tau*i/n)*b) for i in range(n)])
    return R
def mix(a,b,t): t=np.clip(t,0,1)[...,None]; return a*(1-t)+b*t
def at(x,y,z,rx=0,ry=0,rz=0,s=1): return Matrix.Translation((x,y,z))@Euler([math.radians(a) for a in(rx,ry,rz)]).to_matrix().to_4x4()@Matrix.Scale(s,4)

def potato():
    m=M('Potato'); r=(0,0,128,128)
    def f(u,v):
        c=mix(hx('b98848'),hx('dcb06a'),v*.9+.1*np.sin(u*25+v*9))
        for _ in range(26):
            a,b=rng.random(2); d=np.hypot((u-a)*1.6,(v-b)); c=mix(c,hx('7a5226'),(.028-d)*60)
        for _ in range(12):
            a,b=rng.random(2); d=np.hypot((u-a)*.7,(v-b)); c=mix(c,hx('9a7038'),(.09-d)*6)
        return c
    m.paint(r,f,8)
    def one(mt,sd,k):
        P=[]
        for j in range(8):
            t=math.pi*j/7; row=[]
            for i in range(10):
                a=math.tau*i/10; p=V((.055*math.sin(t)*math.cos(a),.044*math.sin(t)*math.sin(a),-.040*math.cos(t)))
                p*=1+.32*noise.noise(p*17+V((sd,sd*2,0))); row.append(p)
            P.append(row)
        m.grid(tr(P,mt),r,part=k)
    one(at(-.05,0,.038,0,8,12),3.1,0); one(at(.055,.012,.036,0,-14,-25,.95),8.7,1); one(at(.006,-.012,.094,10,16,8,.9),5.3,2)
    return m
def onion():
    m=M('Onion'); r=(0,0,128,60); q=(0,62,64,64); rt=(66,62,30,20)
    def f(u,v):
        c=mix(hx('d08a38'),hx('eeb866'),.5+.5*np.sin(u*math.tau*9+np.sin(v*6)))
        c=mix(c,hx('8c4a1c'),(np.sin(u*math.tau*17+2)-.86)*5); c=mix(c,hx('9a5a26'),(v-.8)*4); return mix(c,hx('c89a60'),(.12-v)*6)
    m.paint(r,f,8)
    def cut(u,v):
        d=np.hypot((u-.5)*2,(v-.42)*2/.95); c=mix(hx('fdf8e4'),hx('e4e0b0'),(np.sin(d*24)+.35)*1.3)
        c=mix(c,hx('d9d890'),(.18-d)*5); return mix(c,hx('c67a30'),(d-.93)*20)
    m.paint(q,cut,4); m.paint(rt,lambda u,v:mix(hx('8a6a40'),hx('d8c090'),.5+.5*np.sin(u*40)),8)
    prof=[(0,.004),(.022,.003),(.045,.018),(.055,.042),(.049,.066),(.030,.084),(.012,.096),(.008,.116),(.012,.126),(0,.120)]
    m.grid(tr(rev(prof,12),at(-.035,.02,0,0,-5,0)),r)
    P=[[(rr*math.cos(math.pi*i/7),rr*math.sin(math.pi*i/7),z) for i in range(8)] for rr,z in prof[:8]]
    P.append([(0,0,.116)]*8)
    mt=at(.045,-.045,.001,-14,0,10,.92); m.grid(tr(P,mt),r,closed=False,part=1)
    # 잘린 면
    ring=[(-rr,0,z) for rr,z in prof[:8]]+[(rr,0,z) for rr,z in prof[7:0:-1]]
    b=len(m.v); m.v+=[tuple(mt@V(p)) for p in ring]+[tuple(mt@V((0,0,.046)))]
    uv=lambda p:m.uv(q,.5+p[0]/.112,min(1,.03+p[2]/.118))
    for i in range(len(ring)):
        k=(i+1)%len(ring); a,c=ring[k],ring[i]
        if (V(a)-V(c)).length<1e-6: continue
        m.face([b+k,b+i,b+len(ring)],[uv(a),uv(c),uv((0,0,.046))],False,'cut')
    # 뿌리
    for j in range(5):
        a=j*1.25; m.grid(tr(tube([(0,0,.006),(.012*math.cos(a),.012*math.sin(a),.001),(.022*math.cos(a),.022*math.sin(a),.0)],[.003,.002,.0005],3),at(-.035,.02,0)),rt,part=5+j)
    return m
def mushroom():
    m=M('Mushroom'); r=(0,0,128,62); g=(0,64,64,40); st=(66,64,62,62)
    def f(u,v):
        c=mix(hx('8a4e2a'),hx('c08050'),v*1.2-.1)
        for _ in range(34):
            a,b=rng.random(2); c=mix(c,hx('ecd0a4'),(.03+.02*rng.random()-np.hypot((u-a)*1.5,(v-b)*.9))*45)
        return c
    m.paint(r,f,8); m.paint(g,lambda u,v:mix(hx('c9a478'),hx('f0dcb4'),.5+.8*np.sin(u*math.tau*16)),5)
    m.paint(st,lambda u,v:mix(hx('d9bf94'),hx('fbeed2'),v*.6+.3+.25*np.sin(u*50)),6)
    def one(mt,k,h=.05):
        m.grid(tr(rev([(0,0),(.018,0),(.020,.012),(.015,.03),(.017,h+.006)],7),mt),st,part=(k,0))
        m.grid(tr(rev([(.012,h+.006),(.034,h),(.048,h-.004)],10),mt),g,part=(k,1))
        m.grid(tr(rev([(.048,h-.004),(.054,h+.006),(.050,h+.022),(.036,h+.038),(.018,h+.046),(0,h+.048)],10),mt),r,part=(k,2))
    one(at(-.006,.02,0,0,-4,0,1.12),0,.062); one(at(-.062,-.022,.002,4,-14,40,.74),1,.045); one(at(.058,-.018,.002,6,13,80,.86),2,.045)
    return m
def tofu():
    m=M('Tofu'); side=(0,0,80,40); top=(0,42,80,46); ty=(0,90,128,36); inn=(82,0,46,40); end=(82,42,46,46)
    def tf(u,v):
        c=mix(hx('e8dec2'),hx('fffaf0'),v*.5+.5)
        for _ in range(40):
            a,b=rng.random(2); c=mix(c,hx('cfc09a'),(.018-np.hypot((u-a)*1.7,v-b))*60)
        return c
    for q in(side,top,end): m.paint(q,tf,4)
    m.paint(ty,lambda u,v:mix(hx('2f7a4c'),hx('4fa468'),v),4); m.paint(inn,lambda u,v:mix(hx('24603c'),hx('3a8854'),v),4)
    # 앞 라벨
    x,y,w,h=ty; lab=['#######.#.....#','#.......#######','#.......#.....#','#######.#######','...............','#######.#######','...#.......#...','...#.......#...']
    ox=x+13; m.tex[y+9:y+27,ox-6:ox+21]=hx('f7f0dc')
    for j,row in enumerate(lab):
        for i,ch in enumerate(row):
            if ch=='#': m.tex[y+9+(14-j)-1,ox+i]=hx('1f5c38')
    def box(lo,hi,bev,qs,mt,k):
        (a,b,c),(d,e,f)=lo,hi
        def quad(ps,q): 
            i=len(m.v); m.v+=[tuple(mt@V(p)) for p in ps]; m.face(range(i,i+4),[m.uv(q,*t) for t in((0,0),(1,0),(1,1),(0,1))],False,(k,i))
        s=bev; F,B,L,Rr=b,e,a,d
        z0,z1=c,f-s
        quad([(L+s,F,z0),(Rr-s,F,z0),(Rr-s,F,z1),(L+s,F,z1)],qs[0]); quad([(Rr-s,B,z0),(L+s,B,z0),(L+s,B,z1),(Rr-s,B,z1)],qs[0])
        quad([(Rr,F+s,z0),(Rr,B-s,z0),(Rr,B-s,z1),(Rr,F+s,z1)],qs[2]); quad([(L,B-s,z0),(L,F+s,z0),(L,F+s,z1),(L,B-s,z1)],qs[2])
        quad([(L+s,F+s,f),(Rr-s,F+s,f),(Rr-s,B-s,f),(L+s,B-s,f)],qs[1])
        quad([(L+s,F,z1),(Rr-s,F,z1),(Rr-s,F+s,f),(L+s,F+s,f)],qs[1]); quad([(Rr-s,B,z1),(L+s,B,z1),(L+s,B-s,f),(Rr-s,B-s,f)],qs[1])
        quad([(Rr,F+s,z1),(Rr,B-s,z1),(Rr-s,B-s,f),(Rr-s,F+s,f)],qs[1]); quad([(L,B-s,z1),(L,F+s,z1),(L+s,F+s,f),(L+s,B-s,f)],qs[1])
        for (p,q2) in(((L,F+s),(L+s,F)),((Rr-s,F),(Rr,F+s)),((Rr,B-s),(Rr-s,B)),((L+s,B),(L,B-s))):
            quad([(p[0],p[1],z0),(q2[0],q2[1],z0),(q2[0],q2[1],z1),(p[0],p[1],z1)],qs[2])
            cx,cy=(L+s if p[0]<(L+Rr)/2 else Rr-s),(F+s if p[1]<(F+B)/2 else B-s)
            i=len(m.v); m.v+=[tuple(mt@V(t)) for t in((p[0],p[1],z1),(q2[0],q2[1],z1),(cx,cy,f))]; m.face(range(i,i+3),[m.uv(qs[1],*t) for t in((0,0),(.1,0),(.1,.1))],False,(k,i))
    box((-.078,-.042,.008),(.038,.045,.082),.005,(side,top,end),at(0,0,0),0)
    box((-.013,-.043,0),(.013,.043,.074),.004,(side,top,end),at(.059,0,.008,0,7,0),1)
    # 접시: 바깥벽, 테두리, 안쪽
    def loop(x,y,z): 
        c=.012; return [(-x+c,-y,z),(x-c,-y,z),(x,-y+c,z),(x,y-c,z),(x-c,y,z),(-x+c,y,z),(-x,y-c,z),(-x,-y+c,z)]
    def wall(A,Bb,q,k):
        n=8
        for i in range(n):
            j=(i+1)%n; b=len(m.v); m.v+=[A[i],A[j],Bb[j],Bb[i]]
            uu=(0,1) if i in(0,4) else (.55,.98) if i in(2,6) else (.5,.54)
            m.face(range(b,b+4),[m.uv(q,uu[0],0),m.uv(q,uu[1],0),m.uv(q,uu[1],1),m.uv(q,uu[0],1)],False,(k,i))
    a0,a1,a2,a3=loop(.082,.050,0),loop(.092,.058,.030),loop(.088,.054,.030),loop(.080,.048,.006)
    wall(a0,a1,ty,'w'); wall(a1,a2,inn,'r'); wall(a2,a3,inn,'i')
    for lp,flip in((a3,False),(a0,True)):
        b=len(m.v); m.v+=lp; ids=list(range(b,b+8)); uv=[m.uv(inn,.5+p[0]*5,.5+p[1]*8) for p in lp]
        if flip: ids.reverse(); uv.reverse()
        m.face(ids,uv,False,('b',flip))
    return m
def chili():
    m=M('Chili'); rd=(0,0,84,84); gr=(86,0,42,84); cp=(0,86,84,42)
    def sk(a,b,hl):
        def f(u,v): c=mix(hx(a),hx(b),v*.9); return mix(c,hx(hl),(np.sin(u*math.tau*2+1.2)-.8)*2.6)
        return f
    m.paint(rd,sk('a01c1c','d8302a','ff8a70'),7); m.paint(gr,sk('2f6a28','4f9a3a','a8dc78'),6)
    m.paint(cp,lambda u,v:mix(hx('3a7030'),hx('78b04c'),v*.6+.3*np.sin(u*40)),7)
    def one(mt,tx,k,bend):
        n=9; n=8; pts=[(-.105+.165*(j/(n-1)),0,bend*((j/(n-1)-.55)**2)*4-.0) for j in range(n)]
        rad=[.0008,.007,.012,.015,.017,.0175,.016,.011]
        m.grid(tr(tube(pts,rad,7),mt),tx,part=(k,0))
        e=V(pts[-1]); d=(e-V(pts[-2])).normalized()
        m.grid(tr(tube([e-d*.007,e-d*.001,e+d*.005,e+d*.010,e+d*.022+V((0,0,.003)),e+d*.036+V((0,0,.010)),e+d*.0365+V((0,0,.010))],[.0195,.0185,.012,.0048,.0038,.0046,0],6),mt),cp,part=(k,1))
    one(at(0,-.022,.0195,0,0,4),rd,0,.012); one(at(.008,.024,.0195,0,0,176),gr,1,.012); one(at(.004,0,.052,0,-9,-10),rd,2,.018)
    return m
def corn():
    m=M('Corn'); k=(0,0,80,96); lf=(82,0,46,96); st=(0,98,60,28)
    def f(u,v):
        a=(u*12)%1; row=np.floor(u*12); b=(v*17+.5*(row%2))%1
        c=mix(hx('f0b428'),hx('ffdc58'),1.2-2*np.hypot(a-.45,b-.55)); return mix(c,hx('a86c14'),(np.maximum(abs(a-.5),abs(b-.5))-.38)*12)
    m.paint(k,f,6)
    m.paint(lf,lambda u,v:mix(mix(hx('4f9038'),hx('a8d070'),v*.9),hx('d4eca0'),(np.sin(u*math.tau*5)-.72)*2.2),7)
    m.paint(st,lambda u,v:mix(hx('8aa858'),hx('c4d490'),v),6)
    m.grid(rev([(0,.016),(.030,.018),(.037,.045),(.037,.090),(.034,.130),(.027,.165),(.015,.190),(0,.198)],12),k)
    m.grid(rev([(0,0),(.013,0),(.012,.014),(.020,.022)],8),st,part='s')
    for q in range(6):
        a=math.tau*q/6+.52; big=q%2; H=.15 if big else .115; O2=.054 if big else .050; P=[]
        for j in range(6):
            t=j/5; r=.017+.026*math.sin(min(1,t*2)*math.pi/2)+max(0,t-.45)**2*(O2-.040)*3.0; z=.008+H*t-max(0,t-.7)**2*.22
            w=[.55,.62,.56,.44,.26,.02][j]; w*=(.04/max(r,.04))*1.05
            P.append([(r*(1+.05*(i==1))*math.cos(a+w*(i-1)),r*(1+.05*(i==1))*math.sin(a+w*(i-1)),z) for i in range(3)])
        m.grid(P,lf,closed=False,part=('l',q),double=True)
    return m

def normals(m):
    acc={}; fn=[]
    for ids,uv,sm,part in m.f:
        p=[V(m.v[i]) for i in ids]; n=V((0,0,0))
        for a in range(1,len(p)-1): n+=(p[a]-p[0]).cross(p[a+1]-p[0])
        n.normalize(); fn.append(n)
        for i in (ids if sm else ()):
            q=(part,tuple(round(c,5) for c in m.v[i])); acc[q]=acc.get(q,V((0,0,0)))+n
    return [[(acc[(part,tuple(round(c,5) for c in m.v[i]))].normalized() if sm else fn[k]) for i in ids] for k,(ids,uv,sm,part) in enumerate(m.f)]
def finish(m):
    z=min(p[2] for p in m.v); cx=(min(p[0] for p in m.v)+max(p[0] for p in m.v))/2; cy=(min(p[1] for p in m.v)+max(p[1] for p in m.v))/2
    m.v=[(p[0]-cx,p[1]-cy,p[2]-z) for p in m.v]
    d=f'{OUT}/{m.name}'; os.makedirs(d,exist_ok=True)
    N=normals(m); L=[f'o {m.name}_PS1']; vt=[];vn=[];F=[]; vs=[]
    # 다른 PS1 모델처럼 꼭짓점, UV, 노멀을 같은 번호로 묶고 삼각형으로 나눈다
    idx={}
    def key(v,t,n):
        q=(tuple(round(c,6) for c in(-v[0],v[2],v[1])),tuple(round(c,6) for c in t),tuple(round(c,4) for c in(-n[0],n[2],n[1])))
        if q not in idx: idx[q]=len(idx)+1
        return idx[q]
    tri=0
    for (ids,uv,sm,p),n in zip(m.f,N):
        ks=[key(m.v[i],t,nn) for i,t,nn in zip(ids,uv,n)]
        for a in range(1,len(ks)-1): F.append('f '+' '.join(f'{q}/{q}/{q}' for q in(ks[0],ks[a],ks[a+1]))); tri+=1
    fm=lambda t,v:t+' '+' '.join(f'{c+0:.6g}' for c in v)
    L+=[fm('v',q[0]) for q in idx]+[fm('vt',q[1]) for q in idx]+[fm('vn',q[2]) for q in idx]+F
    open(f'{d}/{m.name}_PS1.obj','w',newline='\n').write('\n'.join(L)+'\n')
    # 색 단계를 줄여 PS1 느낌
    tx=np.clip(np.round(np.clip(m.tex,0,255)/8)*8,0,255)/255
    im=bpy.data.images.new(m.name+'_Tex',T,T); im.pixels=np.dstack([tx,np.ones((T,T))]).astype(np.float32).ravel().tolist()
    im.filepath_raw=f'{d}/{m.name}_PS1_Tex.png'; im.file_format='PNG'; im.save()
    b=[max(p[i] for p in m.v)-min(p[i] for p in m.v) for i in range(3)]
    info[m.name]=dict(size=b,tris=tri,scale=1.92/max(b[0],b[2])); print('MODEL',m.name,tri,[round(x,3) for x in b])
def load(path,tex):
    bpy.ops.wm.obj_import(filepath=path,forward_axis='Y',up_axis='Z'); o=bpy.context.selected_objects[0]
    # obj(x,y,z) -> 블렌더(-x,z,y): 유니티에서 카메라가 보는 앞면이 -Y가 된다
    o.matrix_world=Matrix(((-1,0,0,0),(0,0,1,0),(0,1,0,0),(0,0,0,1))); bpy.context.view_layer.update()
    mt=bpy.data.materials.new(o.name); mt.use_nodes=True; nt=mt.node_tree; ti=nt.nodes.new('ShaderNodeTexImage'); ti.image=bpy.data.images.load(tex); ti.interpolation='Closest'
    bs=nt.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value=.9; bs.inputs['Specular IOR Level'].default_value=.1
    nt.links.new(ti.outputs['Color'],bs.inputs['Base Color']); mt.use_backface_culling=True
    o.data.materials.clear(); o.data.materials.append(mt); return o
bpy.ops.wm.read_factory_settings(use_empty=True)
for f in(potato,onion,mushroom,tofu,chili,corn): finish(f())
sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=48; sc.cycles.use_denoising=False; sc.view_settings.view_transform='Standard'; sc.render.film_transparent=True
w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(1,1,1,1); w.node_tree.nodes['Background'].inputs[1].default_value=.55
sun=bpy.data.objects.new('s',bpy.data.lights.new('s','SUN')); sun.data.energy=2.4; sun.data.angle=.2; sun.rotation_euler=(math.radians(48),0,math.radians(-28)); sc.collection.objects.link(sun)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); cam.data.type='ORTHO'; sc.collection.objects.link(cam); sc.camera=cam
obs={n:load(f'{OUT}/{n}/{n}_PS1.obj',f'{OUT}/{n}/{n}_PS1_Tex.png') for n in info}
sc.render.resolution_x=sc.render.resolution_y=128; sc.render.filter_size=.01; cam.rotation_euler=(math.pi/2,0,0)
for n,o in obs.items():
    for p in obs.values(): p.hide_render=p!=o
    k=2/info[n]['scale']; cam.data.ortho_scale=k; h=info[n]['size'][2]
    cam.location=(0,-1,k/2-.04/info[n]['scale'])   # 바닥이 음식 기준 y=-0.96에 온다
    sc.render.filepath=f'{OUT}/{n}/{n}_PS1_Sprite.png'; bpy.ops.render.render(write_still=True)
    im=bpy.data.images.load(sc.render.filepath); a=np.array(im.pixels).reshape(128,128,4); a[...,3]=(a[...,3]>.5); a[a[...,3]==0]=0
    im.pixels=a.astype(np.float32).ravel().tolist(); im.save()
    # 콜라이더: 가운데에서 바깥으로 쏜 선 40개의 가장 먼 점
    ys,xs=np.nonzero(a[...,3]); c0,c1=xs.mean(),ys.mean(); pts=[]
    for q in range(40):
        t=math.tau*q/40; best=0
        for r in np.arange(0,95,.5):
            x,y=int(c0+.5+r*math.cos(t)),int(c1+.5+r*math.sin(t))
            if 0<=x<128 and 0<=y<128 and a[y,x,3]: best=r
        pts.append(((c0+.5+best*math.cos(t))/64-1,(c1+.5+best*math.sin(t))/64-1))
    info[n]['pts']=pts; info[n]['front']=-info[n]['size'][1]/2*info[n]['scale']
json.dump(info,open(f'{PREV}/info.json','w'))
# 비교 그림: 새 모델 6개 + 팀의 기존 모델 3개
ref=[load(f'{PS1}/{n}/{n}_PS1.obj',f'{PS1}/{n}/{n}_PS1_Tex.png') for n in('Carrot','Broccoli','Tomato')]
al=list(obs.values())+ref
for i,o in enumerate(al):
    o.hide_render=False; s=.2/max(o.dimensions); o.matrix_world=Matrix.Translation(((i%3)*.27,-(i//3)*.0,-(i//3)*.27))@Matrix.Rotation(math.radians(22),4,'X')@Matrix.Rotation(math.radians(25),4,'Z')@Matrix.Scale(s,4)@o.matrix_world
sc.render.film_transparent=False; sc.render.resolution_x=sc.render.resolution_y=1000; sc.render.filter_size=1; cam.data.ortho_scale=.84; cam.location=(.27,-2,-.19); w.node_tree.nodes['Background'].inputs[0].default_value=(.6,.68,.72,1); w.node_tree.nodes['Background'].inputs[1].default_value=.8
sc.render.filepath=f'{PREV}/models.png'; bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=f'{PREV}/Food_PS1_New.blend')
