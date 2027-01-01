# 바나나와 옥수수를 다시 만든다. 도구(M, tube, rev, finish ...)는 make_food_ps1.py의 것을 그대로 쓴다.
import os,sys
_src=open(os.environ['FOOD_SRC'],encoding='utf8').read()
exec(_src[:_src.index('def potato')]); exec(_src[_src.index('def normals'):_src.index('for f in(potato')])
def banana():
    m=M('Banana'); sk=(0,0,128,84); cr=(0,86,60,40); tp=(64,86,40,24)
    def f(u,v):  # u: 둘레(모서리 5개), v: 꼭지에서 끝으로
        e=abs(((u*5)%1)-.5)*2           # 모서리에서 1
        c=mix(hx('e0b41e'),hx('fbdc4a'),1-e**2); c=mix(c,hx('a87c12'),(e-.80)*3.2)
        c=mix(c,hx('a9b43a'),(.17-v)*6); c=mix(c,hx('b9a035'),(v-.90)*7)
        for _ in range(36):
            a,b=rng.random(2); d=np.hypot((u-a)*2.2,(v-b)*.8); c=mix(c,hx('7c5216'),(.012+.020*rng.random()-d)*60)
        return c
    m.paint(sk,f,9)
    m.paint(cr,lambda u,v:mix(hx('8a8232'),hx('5c4a20'),v*1.1+.15*np.sin(u*40)),8)
    m.paint(tp,lambda u,v:mix(hx('4a3316'),hx('20150c'),v),5)
    N=8
    for k in range(4):
        L=[.160,.170,.164,.148][k]; a0=math.radians([-60,-45,-30,-15][k]); a1=math.radians([36,47,58,69][k]); y1=[-.030,-.010,.011,.030][k]
        p=V((0,0,0)); pts=[]
        for j in range(N+1):
            t=j/N; pts.append(V((p.x,y1*min(1,t*2.2)**.8,p.z))); th=a0+(a1-a0)*(t*.55+.45*t*t); p=p+V((math.cos(th),0,math.sin(th)))*L/N
        rad=[.0078,.0110,.0172,.0200,.0206,.0202,.0184,.0138,.0060]
        m.grid(tube(pts,rad,8),sk,part=('b',k))
        d=(pts[-1]-pts[-2]).normalized(); q=pts[-1]
        m.grid(tube([q-d*.001,q+d*.006,q+d*.0062],[.0066,.0050,0],6),tp,part=('t',k))
    m.grid(tube([V((-.019,0,.021)),V((-.018,0,.020)),V((-.009,0,.008)),V((.004,0,-.002)),V((.014,0,-.006)),V((.016,0,-.007))],[0,.0115,.0125,.0170,.0140,0],8),cr,part='c')
    return m
def corn():
    m=M('Corn'); k=(0,0,80,96); lf=(82,0,46,96); st=(0,98,60,28)
    tone=rng.random((18,14))
    def f(u,v):
        cu,cv=u*13,v*17; a,b=cu%1-.5,cv%1-.5; t=tone[np.minimum(cv.astype(int),17),np.minimum(cu.astype(int),13)]
        d=(np.abs(a*2)**2.6+np.abs(b*2)**2.6)**(1/2.6)          # 모서리가 둥근 알갱이
        c=mix(hx('eeb024'),hx('fbd044'),t); c=mix(c,hx('fff0a0'),.9-2.6*np.hypot(a+.12,b-.16)); return mix(c,hx('b87416'),(d-.80)*4)
    m.paint(k,f,7)
    m.paint(lf,lambda u,v:mix(mix(hx('c2d68a'),hx('5f9c40'),v*1.5),hx('d8eaa6'),(np.sin(u*math.tau*5)-.60)*1.5)*(1-.12*np.clip(v-.75,0,1)*4)[...,None],6)
    m.paint(st,lambda u,v:mix(hx('93ac5c'),hx('c9d698'),v),6)
    m.grid(rev([(.030,.020),(.0365,.045),(.0375,.080),(.036,.115),(.032,.145),(.025,.170),(.015,.188),(0,.197)],14),k)
    m.grid(rev([(0,-.016),(.0125,-.016),(.0115,-.005),(.0185,.0045),(.0300,.018)],8),st,part='s')
    # (방향, 길이, 반너비, 벌어짐): 앞(-90도)은 비워서 알갱이가 보이게 한다
    for q,(deg,H,W,O2) in enumerate([(-90,.062,.95,.000),(-22,.150,.80,.030),(-158,.138,.80,.036),(38,.172,.78,.016),(142,.165,.78,.022),(90,.120,.80,.006)]):
        a=math.radians(deg); P=[]; n=7
        for j in range(n+1):
            t=j/n; z=.004+H*t; r=.016+(.0268+.0011*(q%3))*math.sin(min(1,(z-.002)/.042)*math.pi/2)
            if z>.118: r-=(z-.118)**2*3.2
            r+=O2*max(0,(t-.35)/.65)**1.9
            w=W*[1,1,1,.93,.80,.60,.34,.03][j]; bend=.10*t*t*(1 if q%2 else -1)
            P.append([(r*(1+(.10*t if i==2 else 0))*math.cos(a+bend+w*(i-2)/2),r*(1+(.10*t if i==2 else 0))*math.sin(a+bend+w*(i-2)/2),z-O2*max(0,t-.6)**2*.9) for i in range(5)])
        m.grid(P,lf,closed=False,part=('l',q),double=True)
    return m
