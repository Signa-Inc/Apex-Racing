# cmp.sh файл.blend виды…
f=$1; shift; printf '%s\n' "$@" | xargs -P 2 -I{} bash -c '/e/Blender/blender.exe -b -t 3 --factory-startup --python view.py -- '$f' mine {} 2>&1 | grep -E "BOUNDS|Error"' | tail -1
python - "$@" <<'P'
import sys
from PIL import Image
k=sys.argv[1:]; s=Image.new('RGB',(1600,450*len(k)))
for i,v in enumerate(k):
    s.paste(Image.open('orig/'+v+'.png').convert('RGB').resize((800,450)),(0,450*i)); s.paste(Image.open('mine/'+v+'.png').convert('RGB').resize((800,450)),(800,450*i))
s.save('cmp.png')
P
