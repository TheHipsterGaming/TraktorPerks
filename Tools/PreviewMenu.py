"""Layout preview using the shipped emblems and the menu's reference coordinates.
This is a design render, not an in-game screenshot. No live profile is read.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageChops
import math, re

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/'Preview'; OUT.mkdir(exist_ok=True)
ASSETS=ROOT/'Client'/'Assets'/'Icons'
I='#d4d1ba'; M='#7d8270'; G='#b89e63'; B='#e8c982'; L='#474a3d'; P='#151713'; BG='#0e100e'
image=Image.new('RGB',(1340,860),BG); d=ImageDraw.Draw(image)
fontfile=Path('C:/Windows/Fonts/bahnschrift.ttf')
if not fontfile.exists(): fontfile=Path('C:/Windows/Fonts/arial.ttf')
def font(n): return ImageFont.truetype(str(fontfile),n)
def text(x,y,s,n=13,c=I,align='left'):
    d.multiline_text((x,y),s,font=font(n),fill=c,spacing=4,anchor='ma' if align=='center' else 'ra' if align=='right' else 'la',align=align)
def panel(box): d.rectangle(box,fill=P,outline=L)
def icon(name,cx,cy,size,tint=I):
    im=Image.open(ASSETS/(name+'.png')).convert('RGBA').resize((size,size),Image.Resampling.LANCZOS)
    color=ImageChops.multiply(im.convert('RGB'),Image.new('RGB',im.size,tint)).convert('RGBA')
    color.putalpha(im.getchannel('A')); image.paste(color,(round(cx-size/2),round(cy-size/2)),color)
def hexagon(cx,cy,r,edge=L):
    pts=[(cx+r*.96*math.sin(math.pi*i/3),cy-r*.96*math.cos(math.pi*i/3)) for i in range(6)]
    d.polygon(pts,fill=BG); d.line(pts+[pts[0]],fill=edge,width=2)
def button(box,label,primary=False):
    d.rectangle(box,fill=G if primary else P,outline=G if primary else L)
    x1,y1,x2,y2=box; text((x1+x2)/2,(y1+y2)/2-8,label,13,BG if primary else I,'center')

d.rectangle((0,0,1339,859),outline=L); d.rectangle((0,0,4,96),fill=G)
text(27,18,'TRAKTOR  /  PMC DEVELOPMENT',12,G); text(24,39,'PERK LOADOUT',34)
text(27,83,'ADAPT.  SURVIVE.  ADVANCE.',11,M)
text(874,30,'PMC LEVEL',11,M); text(874,51,'42',29)
text(1032,30,'PRESTIGE',11,M); text(1032,51,'01',29); button((1266,24,1312,70),'X')
d.line((24,115,1316,115),fill=L)
text(27,130,'PERSONAL DOCTRINE  /  3 OF 7 SLOTS AVAILABLE',12,M)
text(1312,125,'POINTS 33 / 84     QUEST BONUS +0',15,I,'right')
panel((24,172,670,576)); text(42,187,'EQUIPPED PERKS',12,M); text(650,187,'01 // 07',11,M,'right')
center=(347,366)
pts=[(347+143*math.cos(-math.pi/2+i*2*math.pi/7),366+143*math.sin(-math.pi/2+i*2*math.pi/7)) for i in range(7)]
for i,p in enumerate(pts):
    dx,dy=p[0]-347,p[1]-366; start=(347+dx/143*68,366+dy/143*68)
    d.line((*start,*p),fill='#33362b'); d.line((*p,*pts[(i+1)%7]),fill='#303329')
hexagon(*center,63); text(347,330,'51',43,B,'center'); text(347,387,'AVAILABLE\nPERK POINTS',10,M,'center')
for i,(x,y) in enumerate(pts):
    hexagon(x,y,46,B if i==0 else I if i<3 else L)
    if i<2: icon('perk-00' if i==0 else 'perk-01',x,y,65)
    elif i==2: d.line((x-10,y,x+10,y),fill=M);d.line((x,y-10,x,y+10),fill=M)
    else: icon('lock',x,y,48,M)
    text(x,y+49,f'{i+1:02} / '+('SLOT' if i<3 else 'LOCKED'),10,I if i<3 else M,'center')
panel((24,586,670,750)); hexagon(78,643,43,G); icon('perk-00',78,643,59)
text(135,600,'DAMAGE REDUCTION',19);text(135,631,'Incoming damage reduction',13,M)
d.rectangle((135,691,354,695),fill=L);d.rectangle((135,691,247,695),fill=G)
text(135,704,'18% / 35%     1 PT PER 1%',12)
button((367,688,406,724),'-');button((412,688,451,724),'+');button((457,688,504,724),'+10');button((517,688,648,724),'UNEQUIP')
panel((688,172,1316,750)); button((700,184,984,219),'GENERIC / 14',True);button((992,184,1304,219),'QUEST PERKS / 13')
d.rectangle((700,232,1304,266),fill=BG,outline=L);text(714,241,'SEARCH PERKS',12,M)
names=re.findall(r'new Definition\("([^"]+)"', (ROOT/'Shared'/'Rules.cs').read_text(encoding='utf-8-sig'))
caps=[35,100,10,25,10,15]; costs=[1,1,2,1,1,1]; values=[18,17,1,1,1,1]
rows=Image.new('RGB',(598,452),P); previous=image; previous_d=d; image=rows; d=ImageDraw.Draw(rows)
for row in range(6):
    y=row*86; d.rectangle((0,y,585,y+80),fill='#292b24' if row==0 else BG,outline=G if row==0 else '#292e24')
    if row<2:d.rectangle((0,y,3,y+80),fill=G)
    hexagon(42,y+40,33);icon(f'perk-{row:02}',42,y+40,47)
    text(86,y+12,names[row].upper(),15)
    text(86,y+44,f'CAP {caps[row]}%    /    {costs[row]} PT PER 1%    /    {values[row]}% ALLOCATED',11,M)
    text(565,y+13,f'SLOT {row+1:02}' if row<2 else 'DRAG TO SLOT',10,G if row<2 else M,'right')
image=previous;d=previous_d;image.paste(rows,(700,278))
d.rectangle((1299,278,1304,446),fill=M)
text(1004,734,'DRAG A PERK INTO AN UNLOCKED HEXAGON',10,M,'center')
text(27,759,'Loadout edited. Save to apply.',12,M);d.line((24,788,1316,788),fill=L)
button((24,803,220,841),'SAVE LOADOUT',True);button((232,803,396,841),'DISCARD / REFRESH');button((408,803,572,841),'REFUND POINTS')
text(1307,802,'UNSAVED CHANGES\nSAVE TO APPLY YOUR DOCTRINE',11,G,'right')
image.save(OUT/'PerkMenu-Preview.png')

sheet=Image.new('RGB',(7*160,4*185),BG);d=ImageDraw.Draw(sheet);image=sheet
for i,name in enumerate(names):
    x=(i%7)*160+80;y=(i//7)*185+69
    hexagon(x,y,58,G if i>=14 else L);icon(f'perk-{i:02}',x,y,86,G if i>=14 else I)
    words=name.split(); lines=['']
    for word in words:
        if len(lines[-1])+len(word)>20:lines.append('')
        lines[-1]+=(' ' if lines[-1] else '')+word
    text(x,y+65,'\n'.join(lines),12,I,'center')
sheet.save(OUT/'Perk-Emblems.png')
print(OUT/'PerkMenu-Preview.png')
