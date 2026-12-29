using System; using System.IO; using System.Collections.Generic;
// Original swing tune written for this game. No samples, everything is synthesized.
public class JazzMaker {
  const int SR = 44100;
  float[] L, R, SL, SR2; int N; double bpm, swing; int tr; Random rnd = new Random(7);
  static readonly string[] Names = {"C","Db","D","Eb","E","F","Gb","G","Ab","A","Bb","B"};
  static int Midi(string s){ int o = s[s.Length-1]-'0'; return Array.IndexOf(Names, s.Substring(0,s.Length-1)) + 12*(o+1); }
  static double Hz(double m){ return 440*Math.Pow(2,(m-69)/12); }
  // chord: root pitch class, tones
  class Ch { public int r; public int[] t; public int[] scale; }
  static Ch C(string s){
    int k = (s.Length>1 && s[1]=='b') ? 2 : 1; var c = new Ch(); c.r = Array.IndexOf(Names,s.Substring(0,k)); string q = s.Substring(k);
    if(q=="m6"){c.t=new[]{0,3,7,9};c.scale=new[]{0,2,3,5,7,9,11};}
    else if(q=="m7"){c.t=new[]{0,3,7,10};c.scale=new[]{0,2,3,5,7,9,10};}
    else if(q=="7"){c.t=new[]{0,4,7,10};c.scale=new[]{0,2,4,5,7,9,10};}
    else if(q=="7b9"){c.t=new[]{0,4,7,10};c.scale=new[]{0,1,4,5,7,8,10};}
    else if(q=="7b5"){c.t=new[]{0,4,6,10};c.scale=new[]{0,2,4,6,8,10};}
    else {c.t=new[]{0,4,7,11};c.scale=new[]{0,2,4,6,7,9,11};}
    return c; }
  // two chords per bar
  const string A = "Cm6 Cm6 Cm6 Cm6 Ab7 Ab7 G7b9 G7b9 Cm6 Cm6 Fm7 Fm7 D7b5 G7b9 Cm6 ";
  const string A1 = A+"G7b9 ", B = "Fm7 Fm7 Bb7 Bb7 EbM EbM EbM EbM AbM AbM D7b5 D7b5 G7b9 G7b9 G7b9 G7b9 ";
  string[] Form = (A1+A1+B+A1).Trim().Split(' ');
  // bar:beat:length
  const string MA = "G4:0.5:.4 C5:1:.4 Eb5:1.5:.8 D5:2.5:.4 C5:3:.6 G4:4:.5 Gb4:6.5:.4 G4:7:.7 C5:8.5:.4 Eb5:9:.4 Gb5:9.5:.8 F5:10.5:.4 Eb5:11:.6 D5:12:.9 B4:13.5:.4 G4:14:.4 Ab4:14.5:.4 B4:15:.7 G4:16.5:.4 C5:17:.4 Eb5:17.5:.8 D5:18.5:.4 C5:19:.6 G4:20:.5 Ab4:22:.4 C5:22.5:.4 F5:23:.7 Ab5:24:.9 Gb5:25:.4 D5:25.5:.4 F5:26:.4 D5:26.5:.4 B4:27:.7 C5:28:.8 G4:30.5:.4 C4:31:.5";
  const string MB = "C5:0:1.4 Ab4:1.5:.5 F5:2:1.4 Eb5:3.5:.5 D5:4:2.3 Bb4:6.5:.4 C5:7:.4 D5:7.5:.5 Eb5:8:1.4 G5:9.5:1.4 F5:11:.5 Eb5:11.5:.5 D5:12:.9 Bb4:13:2 C5:16:1.4 Ab4:17.5:.5 Eb5:18:1.4 D5:19.5:.5 C5:20:.9 Ab5:21.5:1.4 Gb5:23:.9 G5:24:.9 F5:25:.4 D5:25.5:.4 B4:26:.4 Ab4:26.5:.4 G4:27:.8 G4:29:.3 A4:30:.3 B4:31:.3";
  double T(double beat){ double b=Math.Floor(beat), f=beat-b; f = f<=.5 ? f/.5*swing : swing+(f-.5)/.5*(1-swing); return (b+f)*60/bpm; }
  void Add(double t, float[] s, double g, double pan, double send){
    int o=(int)(t*SR); double gl=g*Math.Cos((pan+1)*Math.PI/4), gr=g*Math.Sin((pan+1)*Math.PI/4);
    for(int i=0;i<s.Length;i++){ int k=(((o+i)%N)+N)%N; float a=(float)(s[i]*gl), b=(float)(s[i]*gr); L[k]+=a;R[k]+=b;SL[k]+=(float)(a*send);SR2[k]+=(float)(b*send);} }
  double Hum(double ms){ return (rnd.NextDouble()*2-1)*ms/1000; }
  // plucked/struck tone
  float[] Struck(double f,double dur,double rel,double[] ratio,double[] amp,double[] dec,double trem){
    int n=(int)((dur+rel*4)*SR); var s=new float[n];
    for(int h=0;h<ratio.Length;h++){ double w=2*Math.PI*f*ratio[h]/SR; if(f*ratio[h]>15000)continue; double e=amp[h],d=Math.Exp(-1/(dec[h]*SR)); for(int i=0;i<n;i++){ s[i]+=(float)(e*Math.Sin(w*i)); e*=d; } }
    double kr=Math.Exp(-1/(rel*SR)),r=1; int off=(int)(dur*SR);
    for(int i=0;i<n;i++){ if(i>off) r*=kr; double at=Math.Min(1,i/(.003*SR)); double tm=1-trem*(.5+.5*Math.Sin(2*Math.PI*5.2*i/SR)); s[i]*=(float)(r*at*tm); }
    return s; }
  void Bass(double beat,int m,double len,double v){ var a=new double[9];var r=new double[9];var d=new double[9];
    for(int k=1;k<=9;k++){r[k-1]=k*(1+.0002*k*k);a[k-1]=Math.Abs(Math.Sin(Math.PI*k*.19))/Math.Pow(k,.9);d[k-1]=.75/(1+.45*(k-1));}
    double t=T(beat)+Hum(5); Add(t,Struck(Hz(m),len*60/bpm*.92,.035,r,a,d,0),.27*v,0,.05);
    Add(t,Noise(.02,500,1800,.006),.04*v,0,.05); }
  void Vibes(double beat,int m,double len,double v){ Add(T(beat)+Hum(6),Struck(Hz(m),len*60/bpm+.12,.12,new[]{1.0,4,10.2},new[]{1.0,.22,.07},new[]{1.3,.35,.06},.3),.2*v,.3,.4); }
  void Piano(double beat,int m,double len,double v){ var a=new double[10];var r=new double[10];var d=new double[10];
    for(int k=1;k<=10;k++){r[k-1]=k*Math.Sqrt(1+.0005*k*k);a[k-1]=Math.Pow(k,-1.35)*(k==7?.3:1);d[k-1]=.9/(1+.35*k);}
    Add(T(beat)+Hum(7),Struck(Hz(m),len*60/bpm,.05,r,a,d,0),.13*v,-.35,.25); }
  // sustained wind: kind 0 clarinet, 1 muted trumpet
  void Wind(double beat,int m,double len,double v,int kind,double pan){
    double t=T(beat), dur=Math.Max(.07,T(beat+len)-t); int n=(int)((dur+.07)*SR); var s=new float[n]; double f=Hz(m), sc=0; int H=kind==0?11:16; var am=new double[H+1];
    for(int k=1;k<=H;k++){ double q=f*k; if(q>12000)break; if(kind==0) am[k]=(k%2==1?1.0:.12)/Math.Pow(k,1.25); else if(kind==2) am[k]=(.3+1.3*Math.Exp(-Math.Pow((q-650)/550,2))+.55*Math.Exp(-Math.Pow((q-2100)/700,2)))/Math.Pow(k,.65); else am[k]=(.25+1.6*Math.Exp(-Math.Pow((q-1700)/900,2)))/Math.Pow(k,.55); sc+=am[k]*am[k]; }
    sc=1/Math.Sqrt(sc); double ph=0, lp=0; double at=kind==0?.022:.014;
    for(int i=0;i<n;i++){ double x=(double)i/SR, vib=Math.Min(1,Math.Max(0,(x-.18)/.2)); double cents=(kind==0?9:16)*vib*Math.Sin(2*Math.PI*5.4*x)-45*Math.Exp(-x/.018);
      ph+=2*Math.PI*f*Math.Pow(2,cents/1200)/SR; double e=Math.Min(1,x/at)*(x>dur?Math.Exp(-(x-dur)/.014):1)*(.8+.2*Math.Exp(-x/.09)); double y=0;
      double br=Math.Min(1,.45+x/.05); for(int k=1;k<=H;k++) if(am[k]>0) y+=am[k]*(k>4?br:1)*Math.Sin(ph*k);
      lp+=.25*((rnd.NextDouble()*2-1)-lp); s[i]=(float)(e*(y*sc+lp*(kind==2?.12:.03))); }
    Add(t+Hum(6),s,.17*v,pan,.32); }
  float[] Noise(double dec,double lo,double hi,double at){ int n=(int)((at+dec*6)*SR); var s=new float[n]; double a=1-Math.Exp(-2*Math.PI*hi/SR),b=1-Math.Exp(-2*Math.PI*lo/SR),x=0,x2=0,y=0,y2=0;
    for(int i=0;i<n;i++){ double w=rnd.NextDouble()*2-1; x+=a*(w-x); x2+=a*(x-x2); y+=b*(x2-y); y2+=b*((x2-y)-y2); double t=(double)i/SR; s[i]=(float)((x2-y-y2)*(t<at?t/at:Math.Exp(-(t-at)/dec))); } float pk=1e-9f; foreach(float q in s) pk=Math.Max(pk,Math.Abs(q)); for(int i=0;i<n;i++) s[i]/=pk; return s; }
  void Ride(double b,double v){ double t=T(b)+Hum(4); Add(t,Noise(.16,5000,13000,.001),.085*v,.4,.1);
    Add(t,Struck(1,.5,.05,new[]{3170.0,4310,5230,6890,8120},new[]{.3,.25,.3,.2,.2},new[]{.12,.2,.16,.12,.1},0),.028*v,.4,.1); }
  void Hat(double b,double v){ Add(T(b)+Hum(3),Noise(.028,6000,14000,.001),.12*v,-.3,.08); }
  void Brush(double b,double v){ Add(T(b),Noise(.07,1500,6500,.09),.05*v,-.15,.15); }
  void Snare(double b,double v){ double t=T(b)+Hum(4); Add(t,Noise(.06,900,7000,.001),.2*v,-.1,.2); Add(t,Struck(190,.05,.02,new[]{1.0,1.6},new[]{1.0,.5},new[]{.05,.03},0),.12*v,-.1,.2); }
  void Snap(double b,double v){ double t=T(b); Add(t-.009,Noise(.004,1400,4000,.001),.12*v,-.25,.5); Add(t,Noise(.022,1300,3600,.001),.3*v,-.25,.55); }
  void Kick(double b,double v){ int n=(int)(.22*SR); var s=new float[n]; double p=0; for(int i=0;i<n;i++){double x=(double)i/SR; p+=2*Math.PI*(50+60*Math.Exp(-x/.02))/SR; s[i]=(float)(Math.Sin(p)*Math.Exp(-x/.07));} Add(T(b),s,.35*v,0,.03); }
  Ch At(double beat){ int i=((int)Math.Floor(beat/2+1e-6))%Form.Length; return C(Form[i]); }
  int Low(int pc){ int m=28+((pc+tr-28)%12+12)%12; return m; }
  void WalkBar(double b,double v){ for(int h=0;h<4;h++){ double x=b+h; var c=At(x); int m; var nx=At(b+4); bool two=At(b).r!=At(b+2).r;
      if(h==0||(two&&h==2)) m=Low(c.r);
      else if(h==3){ int g=Low(nx.r); m=g+(rnd.Next(2)==0?-1:1); if(m<28)m=g+1; }
      else if(h==1&&two) m=Low(At(b+2).r)+1;
      else { m=Low(c.r)+c.t[h==1?1:2]; if(m>45)m-=12; if(m<28)m+=12; }
      Bass(x,m,.95,v*(h%2==1?1:.92)); if(rnd.NextDouble()<.12) Bass(x+.5,m,.35,v*.5); } }
  void Comp(double b,double v,double len){ var c=At(b); foreach(int k in new[]{c.t[1],c.t[3],c.t[2]}){ int m=c.r+k+tr+48; while(m>67)m-=12; while(m<55)m+=12; Piano(b,m,len,v);} }
  void Stab(double b,double v,double len){ var c=At(b); int i=0; foreach(int k in new[]{c.t[1],c.t[2],c.t[3]}){ int m=c.r+k+tr+60; while(m>74)m-=12; while(m<62)m+=12; Wind(b,m,len,v,1,-.4+.4*i++);} }
  void Tune(string s,double off,int oct,Action<double,int,double,double> play){ foreach(var q in s.Split(' ')){ var p=q.Split(':'); double b=double.Parse(p[1],System.Globalization.CultureInfo.InvariantCulture),l=double.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture); play(off+b,Midi(p[0])+tr+oct,l,.88+.12*rnd.NextDouble()+(b%1!=0?.06:0)); } }
  void Head(double off,Action<double,int,double,double> a,Action<double,int,double,double> b){ Tune(MA,off,0,a);Tune(MA,off+32,0,a);Tune(MB,off+64,0,b);Tune(MA,off+96,0,a); }
  static bool In(int[] set,int v){ return Array.IndexOf(set,((v%12)+12)%12)>=0; }
  // improvised line: chord tones on the beat, scale or chromatic steps between
  void Solo(double from,double to,int lo,int hi,Action<double,int,double,double> play){
    int cur=(lo+hi)/2, dir=1; string[] cells={"xx xxxx ","x xx xx ","  xxxxx ","xxxxxx  "," xx x xx","x x xxx ","xxx   xx"}; string last="";
    for(double b=from;b<to;b+=4){ string c; do c=cells[rnd.Next(cells.Length)]; while(c==last); last=c; if(((int)((b-from)/4))%4==3) c="x xx    ";
      for(int i=0;i<8;i++){ if(c[i]!=' '){ double x=b+i*.5; var ch=At(x); int[] set=i%2==0?ch.t:ch.scale; int m=cur; int guard=0; do{ m+=dir; }while(!In(set,m-tr-ch.r)&&guard++<12);
          if(rnd.NextDouble()<.18){ int g2=0; do{ m+=dir; }while(!In(ch.t,m-tr-ch.r)&&g2++<12); }
          if(m>hi||m<lo){ dir=-dir; m=cur; guard=0; do{ m+=dir; }while(!In(set,m-tr-ch.r)&&guard++<12);} else if(rnd.NextDouble()<.2)dir=-dir;
          cur=m; bool hold=i==7||c[i+1]==' '; play(x,m,hold?.8:.45,(i%2==1?1:.86)); } } } }
  void Init(double tempo,double sw,int trans,int beats){ bpm=tempo;swing=sw;tr=trans;N=(int)Math.Round(beats*60.0/bpm*SR);L=new float[N];R=new float[N];SL=new float[N];SR2=new float[N]; }
  static float[] Verb(float[] x,int off,double fb){ int n=x.Length; var o=new float[n]; int[] D={1557,1617,1491,1422,1277,1356};
    foreach(int d0 in D){ int d=d0+off; var b=new float[d]; int p=0; double lp=0; for(int pass=0;pass<2;pass++) for(int i=0;i<n;i++){ float y=b[p]; lp=y*.65+lp*.35; b[p]=(float)(x[i]+lp*fb); if(++p==d)p=0; if(pass==1)o[i]+=y/6; } }
    foreach(int d0 in new[]{225,556,441}){ int d=d0+off; var b=new float[d]; int p=0; var z=new float[n]; for(int pass=0;pass<2;pass++) for(int i=0;i<n;i++){ float y=b[p]; float w=o[i]+y*.5f; b[p]=w; if(++p==d)p=0; z[i]=y-w*.5f; } o=z; }
    return o; }
  void Save(string path,double fb){ var a=Verb(SL,0,fb); var b=Verb(SR2,23,fb); double e=0; for(int i=0;i<N;i++){ L[i]+=a[i]*1.3f; R[i]+=b[i]*1.3f; e+=L[i]*L[i]+R[i]*R[i]; }
    double g=.17/Math.Sqrt(e/(2*N)); using(var w=new BinaryWriter(File.Create(path))){ w.Write(new[]{'R','I','F','F'});w.Write(36+N*4);w.Write("WAVEfmt ".ToCharArray());w.Write(16);w.Write((short)1);w.Write((short)2);w.Write(SR);w.Write(SR*4);w.Write((short)4);w.Write((short)16);w.Write("data".ToCharArray());w.Write(N*4);
      for(int i=0;i<N;i++){ w.Write((short)(Math.Tanh(L[i]*g*1.05)*29000)); w.Write((short)(Math.Tanh(R[i]*g*1.05)*29000)); } } }
  public static void Sneak(string path){ var j=new JazzMaker(); j.Init(116,.655,0,256);
    Action<double,int,double,double> vib=(b,m,l,v)=>j.Vibes(b,m,l,v), cla=(b,m,l,v)=>j.Wind(b,m,l,v,0,.12), clLow=(b,m,l,v)=>j.Wind(b,m-12,l,v*.8,0,-.15);
    j.Head(0,(b,m,l,v)=>{ j.Vibes(b,m,l,v*.9); if(b>=32) j.Wind(b,m-12,l,v*.7,0,-.12); },(b,m,l,v)=>j.Wind(b,m,l,v,0,.1));
    j.Solo(128,160,65,84,vib); j.Solo(160,192,58,79,cla); j.Tune(MB,192,0,vib); j.Tune(MA,224,0,(b,m,l,v)=>{cla(b,m,l,v*.75);vib(b,m,l,v*.8);});
    for(int bar=0;bar<64;bar++){ double b=bar*4; int s=bar%32; bool brk=s==23, walk=(s>=16&&s<24)||(bar>=32&&bar<56);
      if(brk){ j.Bass(b,j.Low(7),.5,1); j.Snap(b+1,.8);j.Snap(b+2,.8);j.Snap(b+3,.9); continue; }
      if(walk) j.WalkBar(b,.95); else { int r=j.Low(j.At(b).r), r2=j.Low(j.At(b+2).r); bool two=r!=r2; j.Bass(b,r,.8,1); int f=r+7; if(f>43)f-=12; j.Bass(b+2,two?r2:f,.7,.95); int g=j.Low(j.At(b+4).r); j.Bass(b+3.5,g+1,.4,.7); }
      j.Snap(b+1,.6);j.Snap(b+3,.68);
      if(bar>=8) for(int h=0;h<4;h++) j.Brush(b+h,h%2==1?1:.65);
      if(walk){ j.Ride(b,.55);j.Ride(b+1,.7);j.Ride(b+1.5,.4);j.Ride(b+2,.55);j.Ride(b+3,.7);j.Ride(b+3.5,.4); }
      if(bar>=4){ if(bar%2==0){ j.Comp(b+1.5,.75,.35); } else { j.Comp(b+.5,.6,.3); j.Comp(b+2.5,.75,.35);} } }
    j.Save(path,.74); }
  public static void Rush(string path){ var j=new JazzMaker(); j.rnd=new Random(21); j.Init(212,.615,2,384);
    Action<double,int,double,double> tp=(b,m,l,v)=>j.Wind(b,m,l,v,1,.15), cla=(b,m,l,v)=>j.Wind(b,m,l,v*1.05,0,.25);
    j.Head(0,tp,cla); j.Solo(128,192,64,86,cla); j.Solo(192,224,64,82,tp); j.Solo(224,256,67,88,(b,m,l,v)=>j.Vibes(b,m,l,v*1.2));
    j.Head(256,(b,m,l,v)=>{tp(b,m,l,v);j.Wind(b,m+12,l,v*.55,0,.35);j.Wind(b,m-12,l,v*.5,1,-.3);},(b,m,l,v)=>{tp(b,m,l,v*.9);j.Vibes(b,m+12,l,v*.7);});
    for(int bar=0;bar<96;bar++){ double b=bar*4; int s=bar%32; if(s==23){ j.Bass(b,j.Low(7),.5,1); for(int h=0;h<6;h++) j.Snare(b+1+h*.5,.35+.09*h); j.Kick(b,1); continue; }
      j.WalkBar(b,1); for(int h=0;h<4;h++) j.Kick(b+h,.35); j.Hat(b+1,.6);j.Hat(b+3,.65);
      j.Ride(b,.65);j.Ride(b+1,.85);j.Ride(b+1.5,.5);j.Ride(b+2,.65);j.Ride(b+3,.85);j.Ride(b+3.5,.5);
      if(j.rnd.NextDouble()<.45) j.Snare(b+(j.rnd.Next(2)==0?1.5:2.5),.3); if(bar%8==7){ j.Snare(b+2.5,.5);j.Snare(b+3,.55);j.Snare(b+3.5,.65); }
      j.Comp(b+(bar%2==0?1.5:.5),.9,.3); if(bar%2==1) j.Comp(b+2.5,.85,.3);
      bool band=bar>=64||(bar>=48&&bar<64)||(bar>=8&&bar<16); if(band&&bar%2==1){ j.Stab(b+1.5,.42,.3); j.Stab(b+3,.36,.25); } }
    j.Save(path,.66); }
  // Quirky indie-game tune: staccato tenor sax riff, answered by vibes, over a hopping bass
  const string IA = "Cm6 Cm6 Cm6 Cm6 F7 F7 Cm6 Cm6 Ab7 Ab7 G7b9 G7b9 Cm6 Ab7 G7b9 G7b9 ", IB = "EbM EbM D7b5 G7b9 Cm7 Cm7 F7 F7 Bb7 Bb7 EbM EbM D7b5 D7b5 G7b9 G7b9 ";
  const string TA = "C5:0:.3 Eb5:.5:.3 C5:1.5:.3 Gb5:2.5:.3 F5:3:.3 Eb5:3.5:.4 C5:4.5:.3 G4:5:.8 A4:8:.3 C5:8.5:.3 Eb5:9.5:.3 A5:10.5:.3 G5:11:.3 Eb5:11.5:.4 C5:12.5:.9 Eb5:16:.3 Gb5:16.5:.3 Ab5:17.5:.8 Gb5:18.5:.3 Eb5:19:.3 C5:19.5:.4 B4:20.5:.3 D5:21:.3 F5:21.5:.8 D5:22.5:.3 B4:23:.6 C5:24:.3 C5:24.5:.3 G4:25.5:.4 C5:26.5:.3 Eb5:27:.3 Gb5:27.5:.4 F5:28:.3 D5:28.5:.3 B4:29.5:.3 G4:30:.8";
  const string TV = "G5:6.5:.3 Gb5:7:.3 F5:7.5:.4 Eb5:14:.3 D5:14.5:.3 C5:15:.3 A4:15.5:.4 G5:31:.3 B5:31.5:.3";
  const string TB = "G5:0:1.8 F5:2:.4 Eb5:2.5:.9 D5:4:.9 C5:5.5:.4 B4:6:1.4 C5:8:.9 Eb5:9:.4 G5:9.5:1.8 F5:12:.9 Eb5:13.5:.4 C5:14:1.3 D5:16:1.4 F5:17.5:.4 Ab5:18:1.4 G5:20:.9 Eb5:21.5:.4 Bb4:22:1.3 C5:24:.4 D5:24.5:.4 Gb5:25.5:.9 Ab5:27:.8 G5:28:.4 Ab5:28.5:.4 G5:29.5:.3 D5:30:.3 B4:30.5:.3 G4:31:.6";
  void Block(double b,double hz,double v){ Add(T(b)+Hum(3),Struck(hz,.05,.02,new[]{1.0,2.6,4.1},new[]{1.0,.35,.15},new[]{.035,.018,.01},0),.13*v,.35,.35); }
  public static void Indie(string path){ var j=new JazzMaker(); j.rnd=new Random(12); j.Form=(IA+IA+IB+IA+IA+IB+IA).Trim().Split(' '); j.Init(132,.65,-3,224);
    Action<double,int,double,double> sax=(b,m,l,v)=>j.Wind(b,m,l,v*1.1,2,.08), vib=(b,m,l,v)=>j.Vibes(b,m,l,v), cla=(b,m,l,v)=>j.Wind(b,m,l,v*.8,0,-.2);
    string parts="AABASBA";
    for(int p=0;p<7;p++){ double o=p*32; char c=parts[p];
      if(c=='A'){ j.Tune(TA,o,0,sax); j.Tune(TV,o,0,vib); if(p==1||p>=3) j.Tune(TA,o,-12,(b,m,l,v)=>cla(b,m,l,v*.7)); }
      else if(c=='B') j.Tune(TB,o,0,p==2?sax:(Action<double,int,double,double>)((b,m,l,v)=>{ j.Vibes(b,m,l,v); j.Wind(b,m-12,l,v*.8,2,-.1); }));
      else j.Solo(o,o+32,58,80,sax); }
    for(int bar=0;bar<56;bar++){ double b=bar*4; int p=bar/8, s=bar%8; bool walk=parts[p]!='A', brk=parts[p]=='A'&&s==7;
      int r=j.Low(j.At(b).r), r2=j.Low(j.At(b+2).r), g=j.Low(j.At(b+4).r), f=r+7;
      if(walk) j.WalkBar(b,.95);
      else if(brk){ j.Bass(b,r,.4,1); j.Bass(b+1.5,r,.4,.9); }
      else { j.Bass(b,r,.5,1); j.Bass(b+1.5,f>43?f-12:f,.4,.8); j.Bass(b+2,r!=r2?r2:r+12,.6,.9); j.Bass(b+3.5,g+(s%2==0?-1:1)<28?g+1:g+(s%2==0?-1:1),.35,.75); }
      j.Snap(b+1,.6); j.Snap(b+3,.68);
      if(!brk){ j.Hat(b+.5,.35); j.Hat(b+2.5,.35); for(int h=0;h<4;h++) j.Brush(b+h,h%2==1?1:.6); }
      if(walk){ j.Ride(b,.5);j.Ride(b+1,.65);j.Ride(b+1.5,.38);j.Ride(b+2,.5);j.Ride(b+3,.65);j.Ride(b+3.5,.38); j.Comp(b+(s%2==0?1.5:.5),.75,.3); if(s%2==1) j.Comp(b+2.5,.75,.3); }
      else if(!brk){ j.Comp(b+1,.55,.2); j.Comp(b+3,.55,.2); if(s%4==1||s%4==3){ j.Block(b+2.5,1150,.8); j.Block(b+3,900,.8); j.Block(b+3.5,1150,.7);} }
      else { j.Block(b+2.5,900,.9); j.Block(b+3,1150,.9); j.Snare(b+3.5,.4); } }
    j.Save(path,.72); }
}
