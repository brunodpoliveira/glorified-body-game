import numpy as np, sys
from PIL import Image, ImageFilter
rng=np.random.default_rng(3)
def look(p, floor, sat, warm, haze, soft, grain, shoulder, gain=1.0, gamma=1.0):
    im=Image.open(p).convert('RGB'); W,H=im.size
    a=np.asarray(im).astype(float)/255
    if soft: a=np.asarray(im.resize((int(W*soft),int(H*soft)),Image.BILINEAR).resize((W,H),Image.BILINEAR)).astype(float)/255
    L=(a@[0.299,0.587,0.114])[...,None]
    a=L+(a-L)*sat                                   # less colour
    a=a/(1+a*shoulder)*(1+shoulder)                 # soft highlights
    # haze: the light in the air (a wide blur of the bright parts)
    g=Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8)).resize((W//8,H//8),Image.BILINEAR).filter(ImageFilter.GaussianBlur(6)).resize((W,H),Image.BILINEAR)
    a=a+np.asarray(g).astype(float)/255*haze
    # one tint: warm in the light, neutral-olive in the shadow
    L=(a@[0.299,0.587,0.114])[...,None]
    a=a+np.array([1.0,0.55,-0.6])*warm*np.clip(L,0,1)+np.array([-0.01,0.004,-0.01])*(1-np.clip(L,0,1))
    a=np.clip(a*gain,0,1)**gamma
    a=floor+(1-floor)*a                # no pure black
    a=a+rng.normal(0,grain,a.shape[:2])[...,None]
    return Image.fromarray((np.clip(a,0,1)*255).astype(np.uint8))
sets={'reA':dict(floor=0.09,sat=0.45,warm=0.06,haze=0.12,soft=0,grain=0.018,shoulder=0.6,gain=0.85,gamma=1.25),
      'reB':dict(floor=0.06,sat=0.65,warm=0.05,haze=0.10,soft=0,grain=0.014,shoulder=0.4,gain=0.9,gamma=1.15)}
G='/home/pc/MEGA/code/glorified-body-game/runs/stills/sweep/'
out='/tmp/claude-1000/-home-pc-MEGA-glorified/8b687da0-e997-4d1c-8ab8-255710beadaa/scratchpad/mock/'
for c in ('G18_nave','G13b_lockdown','G4_nave','W9_lamp','H9_03','G5_car','G18_bar','W15_01'):
    for k,v in sets.items(): look(G+f'Cam_{c}_n4.png',**v).save(out+f'{c}_{k}.png')
