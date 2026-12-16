from PIL import Image, ImageDraw, ImageFont
import json
order="02001b 02002b 02003b 03001a 04001b 04125 04126 04127 09001a 12001a 13001b 18001a 20001b 21001b 21031b 26001b 55027a 55027b 61001a 01094 01095 01096 01040b 11002 11035 11003 11036 16001b 21095 21096 21097 21164 32122a 32122b 40074a 40074b 42001c 45083a 45083b 45184a 45184b 45184c 45185a 45185b 45185c 45186a 45186b 45186c 46001b 48001b 50034a 50129a 50129b 53001b 54001b 60159a 60160a".split()
cards=json.load(open('/home/hatch/workspace/madak-full/MarvelChampionsPC/MarvelChampionsPC.Engine/Data/cards.json'))['cards']
font=ImageFont.truetype('/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc',13)
mask=Image.new('L',(128,128),0); ImageDraw.Draw(mask).ellipse((0,0,127,127),fill=255)
sheet=Image.new('RGB',(10*142,6*172),(32,32,38)); d=ImageDraw.Draw(sheet)
for i,code in enumerate(order):
 cx,cy=(i%10)*142+7,(i//10)*172+4
 im=Image.open(f'/home/hatch/workspace/portraits-work/MarvelChampionsPC/Assets/Portraits/{code}.webp').convert('RGB')
 assert im.size==(128,128)
 sheet.paste(im,(cx,cy),mask); d.ellipse((cx,cy,cx+127,cy+127),outline=(200,200,200))
 label=f"{code} {cards[code].get('ko','')}"
 while d.textlength(label,font=font)>138 and len(label)>4: label=label[:-1]
 d.text((cx+64-d.textlength(label,font=font)/2,cy+132),label,font=font,fill=(240,240,240))
sheet.save('/home/hatch/workspace/portraits-work/build/portrait_sheet_corrected.png')
print(len(order))
