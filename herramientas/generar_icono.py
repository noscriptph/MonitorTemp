# Genera icons/app.ico (requiere: pip install cairocffi pillow). Ejecutar dentro de la carpeta herramientas.
import cairocffi as cairo, io, math
from PIL import Image
def draw(s):
    surf=cairo.ImageSurface(cairo.FORMAT_ARGB32,s,s); c=cairo.Context(surf)
    r=s*0.2
    c.new_sub_path(); c.arc(s-r,r,r,-math.pi/2,0); c.arc(s-r,s-r,r,0,math.pi/2); c.arc(r,s-r,r,math.pi/2,math.pi); c.arc(r,r,r,math.pi,1.5*math.pi); c.close_path()
    c.set_source_rgb(0.13,0.15,0.19); c.fill()
    cx=s*0.5; w=s*0.16
    # tubo
    c.set_source_rgb(0.92,0.92,0.92)
    c.new_sub_path(); c.arc(cx,s*0.22,w,math.pi,0); c.line_to(cx+w,s*0.62); c.line_to(cx-w,s*0.62); c.close_path(); c.fill()
    c.arc(cx,s*0.72,s*0.17,0,2*math.pi); c.fill()
    # mercurio
    c.set_source_rgb(0.86,0.18,0.18)
    c.rectangle(cx-w*0.45,s*0.36,w*0.9,s*0.34); c.fill()
    c.arc(cx,s*0.72,s*0.115,0,2*math.pi); c.fill()
    # marcas
    if s>=32:
        c.set_source_rgb(0.95,0.6,0.1); c.set_line_width(max(1,s*0.03))
        for y in (0.28,0.38,0.48):
            c.move_to(cx+w+s*0.04,s*y); c.line_to(cx+w+s*0.13,s*y); c.stroke()
    b=io.BytesIO(); surf.write_to_png(b); b.seek(0); return Image.open(b).convert("RGBA")
sizes=[16,20,24,32,40,48,64,256]
ims=[draw(x) for x in sizes]
ims[-1].save("../icons/app.ico",format="ICO",sizes=[(x,x) for x in sizes],append_images=ims[:-1])
ims[-1].save("vista_previa.png")
