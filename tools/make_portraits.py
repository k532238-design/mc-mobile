import json, os, sys
from PIL import Image, ImageDraw, ImageFont, ImageOps
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CARDS_JSON=os.environ.get('CARDS_JSON','/home/hatch/workspace/madak-full/MarvelChampionsPC/MarvelChampionsPC.Engine/Data/cards.json')
SRC=os.environ.get('CARDS_SRC','/home/hatch/workspace/madak-images/MarvelChampionsPC/Assets/Cards')
OUT=os.path.join(ROOT,'MarvelChampionsPC/Assets/Portraits')
CROPS=os.path.join(ROOT,'tools/portrait_crops.json')
SHEETS=os.path.join(ROOT,'build')
DEFAULT={'Hero':[95,38,175],'AlterEgo':[95,38,175],'Villain':[95,35,175]}
cards=json.load(open(CARDS_JSON))['cards']
targets=[(k,v) for k,v in cards.items() if v.get('type') in DEFAULT]
targets.sort(key=lambda kv: kv[0])
crops=json.load(open(CROPS)) if os.path.exists(CROPS) else {}
missing=[]
os.makedirs(OUT,exist_ok=True); os.makedirs(SHEETS,exist_ok=True)
for code,v in targets:
    src=os.path.join(SRC,code+'.png')
    if not os.path.exists(src): missing.append(code); continue
    x,y,size=crops.get(code,DEFAULT[v['type']])
    _im=Image.open(src).convert('RGB'); W,H=_im.size
    size=int(size); x=max(0,min(int(x),W-size)); y=max(0,min(int(y),H-size))
    crops[code]=[x,y,size]
    im=_im.crop((x,y,x+size,y+size)).resize((128,128),Image.LANCZOS)
    im.save(os.path.join(OUT,code+'.webp'),quality=85,method=6)
json.dump(crops,open(CROPS,'w'),ensure_ascii=False,indent=1,sort_keys=True)
# sheets 60 each 10x6 circle mask
font=ImageFont.truetype('/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc',13)
mask=Image.new('L',(128,128),0); ImageDraw.Draw(mask).ellipse((0,0,127,127),fill=255)
per=60
for si in range((len(targets)+per-1)//per):
    chunk=targets[si*per:(si+1)*per]
    sheet=Image.new('RGB',(10*142,6*172),(32,32,38)); d=ImageDraw.Draw(sheet)
    for i,(code,v) in enumerate(chunk):
        cx,cy=(i%10)*142+7,(i//10)*172+4
        p=os.path.join(OUT,code+'.webp')
        if os.path.exists(p):
            im=Image.open(p).convert('RGB')
            sheet.paste(im,(cx,cy),mask)
            d.ellipse((cx,cy,cx+127,cy+127),outline=(200,200,200),width=1)
        label=f"{code} {v.get('ko','')}"
        # truncate to fit
        while d.textlength(label,font=font)>138 and len(label)>4: label=label[:-1]
        d.text((cx+64-d.textlength(label,font=font)/2,cy+132),label,font=font,fill=(240,240,240))
    sheet.save(os.path.join(SHEETS,f'portrait_sheet_{si+1}.png'))
print('targets',len(targets),'missing',missing,'sheets',(len(targets)+per-1)//per)
