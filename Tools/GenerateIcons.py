"""Legacy sketch generator. Outputs reference art without replacing shipped generated icons."""
from pathlib import Path
from PIL import Image, ImageDraw
import math

OUT = Path(__file__).resolve().parents[1] / 'Artwork' / 'legacy-generated'
OUT.mkdir(parents=True, exist_ok=True)
SIZE, SCALE = 128, 4

class Emblem:
    def __init__(self):
        self.image = Image.new('RGBA', (SIZE*SCALE, SIZE*SCALE))
        self.d = ImageDraw.Draw(self.image)
    def coords(self, pts): return [(round(x*SIZE*SCALE/100), round(y*SIZE*SCALE/100)) for x,y in pts]
    def line(self, pts, width=4):
        pts = self.coords(pts); w = round(width*SIZE*SCALE/100)
        self.d.line(pts, fill='white', width=w, joint='curve')
        for x,y in (pts[0], pts[-1]): self.d.ellipse((x-w/2,y-w/2,x+w/2,y+w/2), fill='white')
    def poly(self, pts, fill=False, width=4):
        if fill: self.d.polygon(self.coords(pts), fill='white')
        else: self.line(pts+[pts[0]], width)
    def ellipse(self, box, fill=False, width=4):
        pts=self.coords([(box[0],box[1]),(box[2],box[3])])
        self.d.ellipse([*pts[0],*pts[1]], fill='white' if fill else None, outline='white', width=round(width*SIZE*SCALE/100))
    def save(self, name): self.image.resize((SIZE,SIZE), Image.Resampling.LANCZOS).save(OUT/(name+'.png'))

def shield(e): e.poly([(50,12),(78,23),(74,59),(64,74),(50,86),(36,74),(26,59),(22,23)])
def cross(e,x=50,y=48,s=18): e.poly([(x-5,y-s),(x+5,y-s),(x+5,y-5),(x+s,y-5),(x+s,y+5),(x+5,y+5),(x+5,y+s),(x-5,y+s),(x-5,y+5),(x-s,y+5),(x-s,y-5),(x-5,y-5)],True)
def star(e,x=50,y=47,r=23):
    e.poly([(x+math.sin(i*math.pi/5)* (r if i%2==0 else r*.43),y-math.cos(i*math.pi/5)*(r if i%2==0 else r*.43)) for i in range(10)])
def rifle(e):
    e.line([(17,48),(70,48),(70,41),(86,41)],5); e.line([(18,48),(12,61),(27,61),(35,50)],4)
    e.poly([(40,49),(49,49),(48,68),(41,66)],True); e.poly([(52,49),(65,49),(70,65),(62,69)],True)
    e.line([(74,34),(74,46)],3)
def syringe(e):
    e.poly([(35,36),(48,23),(70,45),(57,58)]); e.line([(38,26),(30,34)],4)
    e.line([(42,24),(36,18)],4); e.line([(29,38),(23,32)],4); e.line([(58,58),(73,74)],3)
    e.line([(43,36),(48,41)],3); e.line([(50,29),(55,34)],3)
def wrench(e):
    e.poly([(61,15),(60,31),(70,39),(83,34),(78,50),(66,53),(39,81),(25,78),(21,66),(49,39),(47,26)])
    e.ellipse((28,65,35,72),True,2)

for i in range(27):
    e=Emblem()
    if i==0: shield(e); e.line([(35,48),(46,60),(66,35)],5)
    elif i==1: e.poly([(55,10),(28,54),(47,54),(41,89),(75,40),(55,40)],True)
    elif i==2: e.ellipse((13,13,87,87)); cross(e,50,50,22)
    elif i==3:
        e.poly([(50,12),(73,46),(76,61),(68,78),(50,86),(32,78),(24,61),(27,46)])
        e.line([(49,70),(49,43),(65,32)],3); e.line([(49,54),(37,43)],3)
    elif i==4:
        e.ellipse((29,29,71,71)); e.line([(50,17),(50,35)],3); e.line([(50,65),(50,83)],3)
        e.line([(17,50),(35,50)],3); e.line([(65,50),(83,50)],3); e.line([(31,21),(20,21),(20,32)],4)
        e.line([(69,79),(80,79),(80,68)],4)
    elif i==5:
        e.poly([(34,20),(63,20),(67,32),(56,36),(54,62),(68,75),(63,83),(33,75),(27,61)])
        e.line([(37,34),(52,38)],3); e.line([(34,47),(49,51)],3); e.line([(33,59),(47,64)],3)
    elif i==6:
        e.poly([(22,30),(78,30),(83,79),(17,79)]); e.line([(35,30),(35,18),(65,18),(65,30)],4); cross(e,50,55,17)
    elif i==7:
        e.poly([(31,22),(69,22),(79,38),(77,83),(23,83),(21,38)])
        e.line([(39,21),(39,12),(61,12),(61,21)],3); e.poly([(31,50),(69,50),(69,72),(31,72)],False,3)
        e.line([(23,39),(77,39)],3)
    elif i==8:
        e.poly([(26,70),(30,24),(38,14),(46,24),(42,71)],False,4)
        e.poly([(55,71),(59,24),(67,14),(75,24),(71,71)],False,4); e.line([(23,80),(75,80)],3)
    elif i==9: star(e,50,40,25); e.poly([(35,65),(31,86),(50,76),(69,86),(65,65)],False,3)
    elif i==10: rifle(e); e.line([(26,25),(74,25)],2); e.line([(31,80),(69,80)],2)
    elif i==11:
        e.poly([(18,68),(27,43),(38,31),(49,36),(55,50),(71,42),(80,51),(81,70),(64,81),(38,80)])
        e.line([(27,65),(41,58),(52,61)],4); e.line([(35,31),(34,21),(48,18),(55,29)],4)
    elif i==12:
        e.line([(49,19),(38,14),(25,20),(22,31),(15,39),(18,52),(15,64),(24,76),(38,81),(49,72)],4)
        e.line([(51,19),(62,14),(75,20),(78,31),(85,39),(82,52),(85,64),(76,76),(62,81),(51,72)],4)
        e.line([(50,22),(50,78)],3); e.line([(29,31),(38,38),(30,48),(38,57),(30,67)],3)
        e.line([(71,31),(62,38),(70,48),(62,57),(70,67)],3)
    elif i==13: wrench(e)
    elif i==14: star(e,50,35,22); rifle(e); e.line([(29,82),(71,82)],3)
    elif i==15: shield(e); cross(e,50,45,17); e.line([(38,69),(62,69)],3)
    elif i==16:
        e.poly([(21,24),(42,24),(44,48),(65,58),(78,59),(82,74),(24,74)])
        e.line([(24,82),(81,82)],4); e.line([(50,27),(76,18),(65,33),(82,30),(67,43)],3)
        e.line([(30,36),(40,36)],3); e.line([(31,45),(41,45)],3)
    elif i==17: syringe(e); e.ellipse((13,68,31,86),True)
    elif i==18:
        e.line([(21,55),(24,35),(36,23),(62,23),(76,36),(79,55),(21,55)],4)
        e.line([(36,55),(39,72),(50,81),(63,70),(65,55)],3); e.line([(15,63),(15,78),(26,86)],3); e.line([(85,63),(85,78),(74,86)],3)
    elif i==19: wrench(e); e.line([(17,31),(78,76)],4); e.line([(15,25),(23,19)],5)
    elif i==20:
        e.poly([(28,17),(41,17),(44,29),(56,29),(59,17),(72,17),(75,78),(63,87),(37,87),(25,78)])
        e.line([(36,40),(64,40)],3); e.line([(34,53),(66,53)],3); e.line([(33,67),(67,67)],3)
    elif i==21:
        e.ellipse((30,22,78,78)); e.ellipse((39,31,69,69),False,2)
        e.line([(18,18),(18,80)],4); e.line([(10,18),(10,36),(26,36),(26,18)],3); e.line([(87,18),(84,51),(84,80)],4)
    elif i==22:
        e.poly([(47,16),(62,14),(61,29),(36,62),(29,56)])
        e.line([(25,56),(44,71)],4); e.line([(32,65),(19,82)],5)
        e.poly([(66,48),(86,53),(82,75),(69,87),(56,75),(53,53)],False,3)
    elif i==23:
        e.poly([(13,27),(44,27),(44,70),(29,80),(13,70)]); e.poly([(56,27),(87,27),(87,70),(72,80),(56,70)])
        e.line([(13,39),(44,39)],3); e.line([(56,39),(87,39)],3)
        e.ellipse((26,44,31,49),True); e.ellipse((69,44,74,49),True)
    elif i==24:
        shield(e); e.poly([(50,27),(69,62),(31,62)],False,4); e.ellipse((45,46,55,56),True)
        e.line([(50,18),(50,25)],3); e.line([(25,66),(33,62)],3); e.line([(75,66),(67,62)],3)
    elif i==25:
        for x in (20,40,60): e.poly([(x,29),(x+7,17),(x+14,29),(x+14,75),(x,75)],False,3)
        e.line([(15,44),(79,44)],5); e.line([(15,62),(79,62)],5)
    elif i==26:
        e.poly([(50,12),(70,27),(83,67),(73,83),(27,83),(17,67),(30,27)])
        e.poly([(37,39),(50,31),(63,39),(67,60),(50,72),(33,60)],False,3)
        e.line([(38,49),(45,52)],3); e.line([(62,49),(55,52)],3)
    e.save(f'perk-{i:02}')

e=Emblem(); e.poly([(27,43),(73,43),(73,82),(27,82)],True)
e.line([(35,42),(35,26),(42,18),(58,18),(65,26),(65,42)],6)
# Cut a visible keyhole out of the solid lock body.
e.d.ellipse((*e.coords([(46,53)])[0], *e.coords([(54,61)])[0]), fill=(0,0,0,0))
e.d.polygon(e.coords([(48,59),(52,59),(54,70),(46,70)]), fill=(0,0,0,0)); e.save('lock')
e=Emblem(); e.poly([(50,2),(91.57,26),(91.57,74),(50,98),(8.43,74),(8.43,26)],True); e.save('hex-fill')
e=Emblem(); e.poly([(50,2),(91.57,26),(91.57,74),(50,98),(8.43,74),(8.43,26)],False,2); e.save('hex-edge')
print(f'Generated {len(list(OUT.glob("*.png")))} original UI assets in {OUT}')
