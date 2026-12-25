# go.sh виды… собрать и показать (слева старая, справа новая)
/e/Blender/blender.exe -b -t 4 --factory-startup --python build.py 2>&1 | grep -E "BODY|TOTAL|Error|File|line " 
printf '%s\n' "$@" | xargs -P 2 -I{} bash -c '/e/Blender/blender.exe -b -t 3 --factory-startup --python look.py -- car.blend m {} 2>&1 | grep -E "^[A-Za-z]*Error"'
python - "$@" <<'P'
import sys
from PIL import Image
k=sys.argv[1:]; s=Image.new('RGB',(1920,540*((len(k)+1)//2)))
for i,v in enumerate(k): s.paste(Image.open('m_'+v+'.png').convert('RGB').resize((960,540)),(960*(i%2),540*(i//2)))
s.save('g.png')
P
