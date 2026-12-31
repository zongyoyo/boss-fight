"""Sounds of the OIIA cat's grand spin (sfx.oiia_cat.ult_* and grand_spin_landing), synthesized with numpy: low braams, heavy drums and the gusts of a huge rotor, no melody.
Arc: the air is sucked out -> take-off -> three beats, each heavier, faster and brighter than the one before -> near silence -> dive -> landing, the loudest moment.
The braams sit on D, the key of the trailer score. usage: python oiia_ult.py [out_dir] [name...]
default out_dir: Assets/Audio/Sfx/OiiaCat (same file names, Unity keeps the GUIDs); needs numpy only, e.g. the Python bundled with Blender"""
import os, sys, wave, numpy as np
from concurrent.futures import ProcessPoolExecutor
SR=48000; rng=np.random.RandomState; D1=36.71
secs=lambda d:np.arange(int(d*SR))/SR
def fade(n,a,r):
    e=np.ones(n); a=max(1,int(a*SR)); r=max(1,int(r*SR)); e[:a]*=.5-.5*np.cos(np.pi*np.arange(a)/a)[:n]; e[-r:]*=(.5+.5*np.cos(np.pi*np.arange(r)/r))[-n:]; return e
def pan(x,p): p=np.broadcast_to(np.asarray(p,float),x.shape); return np.stack([x*np.cos((p+1)*np.pi/4),x*np.sin((p+1)*np.pi/4)],1)*1.414
def band(x,shape):
    X=np.fft.rfft(x,axis=0); s=shape(np.fft.rfftfreq(len(x),1/SR)); return np.fft.irfft(X*(s[:,None] if x.ndim>1 else s),len(x),axis=0)
def mix(dur,*parts):  # (sound, start, gain)
    o=np.zeros((int(dur*SR),2))
    for x,at,g in parts: i=int(at*SR); n=min(len(x),len(o)-i); o[i:i+n]+=x[:n]*g
    return o
# --- building blocks
def drum(hi,lo,decay,dur,seed,noise=.4,bend=20):
    t=secs(dur); p=2*np.pi*np.cumsum(lo+(hi-lo)*np.exp(-t*bend))/SR; n=band(rng(seed).normal(0,1,len(t)),lambda f:np.exp(-(f/1100)**2)*(f>50))
    return pan(np.tanh((np.sin(p)*np.exp(-t*decay)+.3*np.sin(1.59*p)*np.exp(-t*decay*2.3)+n*4*noise*np.exp(-t*38))*1.3)*fade(len(t),.002,.08),0)
heavy=lambda seed,hi=120,lo=34,decay=4.5,dur=1.2:drum(hi,lo,decay,dur,seed,.9,16)
def braam(f0,dur,seed,cut,atk=.02,decay=1.3,drive=2.6,voices=7,sag=.5,rel=.35,swell=False):
    """detuned low saws, band-limited (no aliasing), driven into soft clipping for grit; cut = brightness over the sound (Hz points), sag = semitones it sinks"""
    r=rng(seed); t=secs(dur); u=t/dur; c=np.interp(u,np.linspace(0,1,len(cut)),cut); out=np.zeros((len(t),2))
    for v in range(voices):
        o=(1,1,2,1,.5,2,1)[v%7]; ph=2*np.pi*np.cumsum(f0*o*2**((r.normal(0,.09)-sag*u)/12))/SR+r.uniform(0,6.28); x=np.zeros(len(t))
        for k in range(1,int(min(60,5200/(f0*o)))+1): x+=k**-.8*np.exp(-(k*f0*o/c)**1.3)*np.sin(k*ph+r.uniform(0,6.28))
        out+=pan(x,(v/(voices-1)*2-1)*.7)
    out/=np.abs(out).max()+1e-9; e=(u**2.2 if swell else np.exp(-t*decay))*fade(len(t),atk,rel); return np.tanh(out*drive*(.35+.65*e[:,None]/max(e.max(),1e-9)))/np.tanh(drive)*e[:,None]
def wind(dur,seed,f,amp,p=0.,bw=.38):
    """noise through a moving band; f, amp, p are point lists over the sound"""
    n=int(dur*SR); W=2048; H=512; r=rng(seed); x=r.normal(0,1,n+2*W); o=np.zeros(n+2*W); w=np.hanning(W); q=np.fft.rfftfreq(W,1/SR)+1; at=lambda c,u:np.interp(u,np.linspace(0,1,len(c)),c)
    for i in range(0,n+W,H):
        u=np.clip((i-W/2)/n,0,1); c=np.exp(at(np.log(f),u)); o[i:i+W]+=np.fft.irfft(np.fft.rfft(x[i:i+W]*w)*np.exp(-(np.log(q/c)/bw)**2)/np.sqrt(c/1000),W)*w
    o=o[W:W+n]; u=np.linspace(0,1,n); o*=at(amp,u); return pan(o/np.sqrt((o**2).mean()+1e-12)*.25,at(p,u) if np.ndim(p) else p)*fade(n,.01,.06)[:,None]
def rotor(dur,seed,r0,r1,lo,hi,amp,edge=3):
    """a huge blade going round: every pass is a gust with its own doppler; r0 -> r1 passes per second (kept slow: above ~6 it turns into a buzz)"""
    n=240; u=np.linspace(0,1,n); ph=2*np.pi*np.cumsum(r0+(r1-r0)*u)*dur/n; g=(.5+.5*np.cos(ph))**edge; a=np.interp(u,np.linspace(0,1,len(amp)),amp)
    return wind(dur,seed,lo+(hi-lo)*(.5+.5*np.cos(ph-.7))**2,a*(.12+.88*g),.8*np.sin(ph),.5)+.9*wind(dur,seed+1,np.full(4,lo*.42),a*(.3+.7*g),0,.45)
def growl(dur,seed,f=38):  # very low, rough breath of something large
    r=rng(seed); t=secs(dur); j=np.interp(t,np.linspace(0,dur,40),r.normal(0,1,40)); p=np.cumsum(f*(1+.09*j)-6*t/dur)/SR; tr=np.exp(-((p%1)*7))*(1+.35*np.interp(t,np.linspace(0,dur,60),r.normal(0,1,60)))
    x=band(tr-tr.mean()+.12*r.normal(0,1,len(t))*tr,lambda q:np.exp(-((q-190)/110)**2)+.55*np.exp(-((q-520)/170)**2)+.2*np.exp(-((q-1150)/300)**2)); return pan(x/np.abs(x).max(),0)*fade(len(t),.12,.3)[:,None]
def snap(seed,decay=45,top=5200): t=secs(.16); return pan(band(rng(seed).normal(0,1,len(t)),lambda f:np.exp(-(f/top)**2)*(f>400))*np.exp(-t*decay)*fade(len(t),.0008,.05),0)
def thunder(dur,seed,cracks=9,top=6000):
    r=rng(seed); t=secs(dur); o=band(r.normal(0,1,(len(t),2)),lambda f:np.exp(-f/260)*(f>28))*6*(np.exp(-t*2.4)*np.interp(t,np.linspace(0,dur,30),r.uniform(.5,1.2,30)))[:,None]
    for i in range(cracks): a=int(r.exponential(.045)*SR) if i else 0; s=snap(seed+i+1,r.uniform(24,70),top*r.uniform(.5,1)); s=s[:max(0,len(o)-a)]; o[a:a+len(s)]+=s*r.uniform(.5,1.4)*(1.6 if i==0 else 1)
    return o*fade(len(t),.0008,.3)[:,None]
def tear(dur,seed,f,amp,rate=150):  # ripping air: noise broken up by dense random ticks
    r=rng(seed); n=int(dur*SR); k=band((r.uniform(0,1,n)<rate/SR).astype(float)*r.uniform(.3,1.5,n),lambda q:np.exp(-(q/420)**2)); k=np.abs(k)/np.abs(k).max(); return wind(dur,seed+1,f,amp,0,.55)*(.25+2.2*k[:,None])
def quake(dur,seed,lo,decay): t=secs(dur); return band(rng(seed).normal(0,1,(len(t),2)),lambda f:np.exp(-((f-lo)/(lo*.6))**2))*7*(np.exp(-t*decay)*fade(len(t),.005,.2))[:,None]
def grains(seed,n,dur,lo,hi,decay,spread):  # loose stones after an impact
    r=rng(seed); o=np.zeros((int(dur*SR),2))
    for i in range(n): t=secs(.09); a=min(dur-.1,r.exponential(spread)); x=np.sin(2*np.pi*np.exp(r.uniform(np.log(lo),np.log(hi)))*t)*np.exp(-t*r.uniform(.7,1.4)*decay)+band(r.normal(0,1,len(t)),lambda f:np.exp(-((f-2400)/1300)**2))*np.exp(-t*90)*1.2; k=int(a*SR); o[k:k+len(t)]+=pan(x*fade(len(t),.0008,.03),r.uniform(-.9,.9))*r.uniform(.3,1)*np.exp(-a/dur)
    return o
# --- finishing
def room(x,sec,wet,dark=3200):
    n=int(sec*SR); t=secs(sec); ir=sum(band(rng(5+i).normal(0,1,(n,2)),lambda f:np.exp(-f/(dark*(1-.2*i)))*(f>120))*np.clip(1-abs(t/sec*4-i-.5),0,1)[:,None] for i in range(4))*np.exp(-6.5*t/sec)[:,None]; ir[:int(.012*SR)]=0; ir/=np.sqrt((ir**2).sum(0))
    L=len(x)+n; F=1<<int(np.ceil(np.log2(L))); y=np.fft.irfft(np.fft.rfft(x,F,axis=0)*np.fft.rfft(ir,F,axis=0),F,axis=0)[:L]*wet; y[:len(x)]+=x; return y
def eq(f):  # less sub, more chest and edge: laptop and phone speakers play nothing below ~150 Hz
    f=f+1; return (1-.5/(1+np.exp(np.clip((f-96)/14,-50,50))))*(1+.55*np.exp(-(np.log2(f/330)/1.1)**2)+.7*np.exp(-(np.log2(f/2300)/.9)**2))
def finish(x,dur,loud,out=.25):  # loud = rms of the loudest 100 ms
    x=band(band(x,eq)[:int(dur*SR)],lambda f:np.clip(f/30,0,1)); n=int(.1*SR); k=np.sqrt((x[:len(x)//n*n]**2).mean(1).reshape(-1,n).mean(1)).max(); x=np.tanh(x*loud/k*1.05)/1.05; return np.clip(x*fade(len(x),.001,out)[:,None],-.95,.95)
big=lambda x,dur,loud,out,wet=.35,sec=2.:finish(room(x,sec,wet,2300),dur,loud,out)
# --- the sounds
def beat(i):  # i = 0, 1, 2; at most 2 s: the shortest beat lasts 2 s
    parts=[(heavy(21+i),0,1.5),(braam(D1,1.8,30+i,((2000,900,320),(2700,1300,420),(3600,1900,600))[i],decay=(1.4,1.2,.9)[i]),0,1.7),(snap(40+i,30),0,.4),(rotor(1.95,50+2*i,(1.7,2.3,3.)[i],(2.,3.,4.8)[i],230,(900,1300,1900)[i],(.5,.9,1,.5)),0,(.8,.95,1.1)[i])]
    if i==2: parts.append((braam(D1*2,1.9,37,(300,700,2200),swell=True,rel=.1),0,.55))
    return big(mix(1.95,*parts),1.98,(.28,.29,.31)[i],.35)
SOUNDS=dict(
 ult_stare=lambda:big(mix(1.05,(wind(.2,1,(300,900,2400),(.1,.6,1)),0,1.),(drum(75,27,3.2,.85,2,.3,9),.19,1.4),(growl(.85,3),.2,.5)),1.25,.2,.4),
 ult_rise=lambda:big(mix(1.08,(heavy(11,100,36,6,.8),0,.9),(rotor(1.08,12,1.6,3.4,220,1100,(.3,.7,1)),0,1.),(growl(1.08,14,42),0,.6),(braam(D1,1.08,15,(250,600,1500),swell=True,rel=.05),0,.7)),1.35,.24,.28),  # peaks at 1.03 s, where the first beat lands
 ult_note_o=lambda:beat(0), ult_note_i=lambda:beat(1), ult_note_last=lambda:beat(2),
 ult_tick=lambda:finish(mix(.3,(drum(92,42,15,.3,51,.5),0,.8),(drum(230,95,24,.2,53,.4),0,.75),(snap(52,80,2600),0,.3)),.3,.17,.1),
 ult_zone_break=lambda:finish(room(mix(.9,(heavy(61,170,48,9,.6),0,1.1),(thunder(.5,62,7),0,.7),(grains(63,26,.85,400,2600,60,.14),.01,.7),(tear(.3,64,(3200,900),(1,.4,0)),0,.3)),1.,.3,3000),1.1,.2,.4),
 ult_beat=lambda:finish(room(mix(.6,(heavy(65,130,34,7,.6),0,1.5),(braam(D1*2,.45,66,(2600,500),decay=6,rel=.15),0,.8),(snap(67,26),0,.7),(quake(.4,68,90,7),0,.4)),.6,.15,2000),.75,.3,.3),  # short: 0.35 s of silence follows the last one
 ult_dive=lambda:big(mix(.7,(wind(.3,71,(3600,2200,260),(.3,1,.8)),0,1.),(tear(.3,72,(3000,700),(.4,1,.6)),0,.5),(braam(D1*4,.5,73,(2600,1500,300),decay=2,sag=22,rel=.2),0,.8)),1.2,.27,.4),
 grand_spin_landing=lambda:big(mix(2.4,(drum(110,22,1.9,2.4,81,1.2,12),0,1.8),(heavy(82,170,50,8,.8),0,.9),(braam(D1,2.3,83,(3400,1200,300),decay=1.,drive=3.2),0,1.7),(thunder(2.2,84,14),0,.7),(wind(.9,88,(500,2300,500),(.4,1,0)),.04,.9),(grains(86,40,2.,220,1200,50,.45),.12,.35)),2.9,.36,1.,.4,2.4),
 ult_topple=lambda:finish(room(mix(1.95,*[(rotor(.5,90+2*i,2,2,170,h,(.3,1,.3),2),a,g) for i,(a,h,g) in enumerate(((0,900,1.),(.42,700,.85),(.9,480,.7)))],(heavy(96,115,42,8,.8),1.35,1.3),(grains(97,12,.5,220,900,60,.12),1.37,.3)),1.1,.25,2200),2.1,.21,.3))  # sits down at 1.35 s
def render(a):
    out,n=a; x=SOUNDS[n](); w=wave.open(os.path.join(out,n+'.wav'),'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype('<i2').tobytes()); w.close()
    m=x.mean(1); f=np.fft.rfftfreq(len(m),1/SR); S=np.abs(np.fft.rfft(m))**2; b=lambda p,q:100*S[(f>=p)&(f<q)].sum()/S.sum(); return '%-19s %.2f s  peak %.2f  <120 Hz %2.0f%%  120-600 %2.0f%%  600-2k %2.0f%%  >2k %2.0f%%'%(n,len(x)/SR,np.abs(x).max(),b(0,120),b(120,600),b(600,2000),b(2000,24000))
if __name__=='__main__':
    out=sys.argv[1] if len(sys.argv)>1 else os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','Assets','Audio','Sfx','OiiaCat')
    with ProcessPoolExecutor(6) as ex: print('\n'.join(ex.map(render,[(out,n) for n in(sys.argv[2:] or SOUNDS)])))
