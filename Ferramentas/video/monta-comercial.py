"""Monta o comercial de 30 s do Banana Roulette: cenas da gravacao feita dentro do jogo + UMA musica continua.

A musica (compoe-musica.py) tem 120 batidas por minuto e os cortes caem nas batidas. O som do jogo nao entra:
so a trilha, para os cortes nao trocarem de musica. Cenas em zoom usam "crop" + escala sem suavizar (o jogo ja
tem pixel aparente, entao o zoom combina).
Uso: python -X utf8 monta-comercial.py [saida.mp4]
"""
import os
import subprocess
import sys

BASE = "C:/Users/Rafael/Documents/Unity/Banana-Roulette-Videos"
G1 = f"{BASE}/gravacao1"   # gameplay completa (historia, partida, vitoria)
G2 = f"{BASE}/vitrine1"    # tela de personagem + os 9 poderes (gravada com -gravar-vitrine)
MUSICA = f"{BASE}/musica-comercial.wav"
SAIDA = sys.argv[1] if len(sys.argv) > 1 else "C:/Users/Rafael/Documents/Unity/Banana-Roulette-Entrega/Banana Roulette - Comercial 30s.mp4"
FPS = 30
FONTE = "C\\:/Windows/Fonts/ariblk.ttf"
AMARELO, CONTORNO, CAIXOTE = "0xFFD23F", "0x1E0F0C", "0xB4844C"

# (pasta, primeiro quadro, quadros, zoom (x, y, largura) ou None)
ABERTURA = [
    (G1, 110, 75, None),               # 0,0  carimbo da Ape Games na tampa (bate em 1,0 s, junto com a musica)
    (G1, 205, 45, None),               # 2,5  frente do caixote: logo BANANA Roulette, desce para o menu
    (G1, 744, 60, None),               # 4,0  o macaco sonha com banana
    (G1, 1370, 60, None),              # 6,0  pavio aceso, o macaco em panico
    (G1, 1500, 60, None),              # 8,0  a bomba cai na roda e voa de um macaco para o outro
    (G1, 6752, 120, (300, 120, 1320)), # 10,0 digita a sequencia e passa a bomba
]
# 14,0 a 18,0: poderes (4 planos de 30 quadros). Sem a gravacao da vitrine, usa o poder da gravacao 1.
PODERES = [(G1, 6700, 60, (300, 60, 1320)), (G1, 6842, 60, (300, 60, 1320))]
# 18,0 a 22,0: tela de personagem (2 planos de 60 quadros). Sem a vitrine, o menu com PERSONAGEM.
PERSONAGEM = [(G1, 270, 120, None)]
FIM = [
    (G1, 3387, 90, (250, 0, 960)),     # 22,0 explosao (o estrondo da musica cai em 24,0), o macaco sai voando
    (G1, 7560, 75, None),              # 25,0 o vencedor comendo banana
]
CARTELA = (G1, 7655, 75)               # 27,5 cartela final sobre o macaco comendo (desfocado e escurecido)

VITRINE = os.path.join(BASE, "vitrine.py")  # se existir, troca PODERES e PERSONAGEM pelos planos escolhidos la
if os.path.exists(VITRINE):
    escolha = {"G1": G1, "G2": G2}
    exec(open(VITRINE, encoding="utf-8").read(), escolha)
    PODERES, PERSONAGEM = escolha["PODERES"], escolha["PERSONAGEM"]

TEXTOS = [
    (4.15, 6.0, ["PARECE BANANA..."]),
    (6.15, 8.0, ["...MAS É DINAMITE!"]),
    (8.15, 10.0, ["NINGUÉM QUER", "SEGURAR"]),
    (10.15, 12.4, ["DIGITE A SEQUÊNCIA"]),
    (12.5, 14.0, ["E PASSE A BOMBA"]),
    (14.1, 18.0, ["USE PODERES"]),
    (18.1, 22.0, ["PERSONALIZE", "SEU MACACO"]),
    (22.15, 25.0, ["CUIDADO:", "ELA EXPLODE!"]),
    (25.15, 27.5, ["SEJA O ÚLTIMO NA RODA"]),
]


def esc(texto):
    return texto.replace(":", "\\:").replace("'", "\\'")


def texto(ini, fim, linhas, tamanho=104, y_base="h*0.72"):
    saida = []
    alfa = f"if(lt(t-{ini}\\,0.15)\\,(t-{ini})/0.15\\,if(gt(t\\,{fim}-0.12)\\,({fim}-t)/0.12\\,1))"
    for i, linha in enumerate(linhas):
        y = f"{y_base}+{i}*{int(tamanho * 1.15)}-{int((len(linhas) - 1) * tamanho * 0.575)}"
        saida.append(
            f"drawtext=fontfile='{FONTE}':text='{esc(linha)}':fontsize={tamanho}:fontcolor={AMARELO}"
            f":borderw=9:bordercolor={CONTORNO}:shadowx=7:shadowy=7:shadowcolor=0x000000@0.55"
            f":x=(w-text_w)/2:y={y}-text_h/2:alpha='{alfa}':enable='between(t\\,{ini}\\,{fim})'")
    return saida


def main():
    planos = ABERTURA + PODERES + PERSONAGEM + FIM
    total_q = sum(p[2] for p in planos) + CARTELA[2]
    if total_q != 900:
        raise SystemExit(f"{total_q} quadros ({total_q / FPS:.2f} s): o comercial precisa de 900 (30 s)")
    entradas, grafo = [], []
    for i, (pasta, q0, n, zoom) in enumerate(planos + [CARTELA + (None,)]):
        entradas += ["-framerate", str(FPS), "-start_number", str(q0), "-t", f"{n / FPS:.4f}", "-i", f"{pasta}/q%05d.jpg"]
        extra = ""
        if zoom:
            x, y, w = zoom
            extra = f",crop={w}:{int(w * 9 / 16)}:{x}:{y},scale=1920:1080:flags=neighbor"
        if i == len(planos):
            extra = ",gblur=sigma=34,eq=brightness=-0.42:saturation=0.7"
        grafo.append(f"[{i}:v]scale=1920:1080,setsar=1,fps={FPS},trim=end_frame={n},setpts=PTS-STARTPTS{extra},setsar=1[v{i}]")
    k = len(planos) + 1
    entradas += ["-i", MUSICA]
    grafo.append("".join(f"[v{i}]" for i in range(k)) + f"concat=n={k}:v=1:a=0[vc]")

    total = total_q / FPS
    filtros = []
    for ini, fim, linhas in TEXTOS:
        filtros += texto(ini, fim, linhas)
    c0 = total - CARTELA[2] / FPS
    a_c = f"if(lt(t-{c0}\\,0.3)\\,(t-{c0})/0.3\\,1)"
    filtros += [
        f"drawtext=fontfile='{FONTE}':text='BANANA ROULETTE':fontsize=160:fontcolor={AMARELO}:borderw=10:bordercolor={CONTORNO}"
        f":shadowx=8:shadowy=8:shadowcolor=0x000000@0.6:x=(w-text_w)/2:y=h*0.36-text_h/2:alpha='{a_c}':enable='gte(t\\,{c0})'",
        f"drawtext=fontfile='{FONTE}':text='Um jogo Ape Games':fontsize=56:fontcolor=white:borderw=4:bordercolor={CONTORNO}"
        f":x=(w-text_w)/2:y=h*0.53-text_h/2:alpha='{a_c}':enable='gte(t\\,{c0}+0.15)'",
        f"drawtext=fontfile='{FONTE}':text='{esc('Jogue agora no Windows')}':fontsize=50:fontcolor={CAIXOTE}:borderw=4:bordercolor={CONTORNO}"
        f":x=(w-text_w)/2:y=h*0.64-text_h/2:alpha='{a_c}':enable='gte(t\\,{c0}+0.3)'",
        f"drawtext=fontfile='{FONTE}':text='{esc('github.com/rafaelrabel0/Banana-Roulette')}':fontsize=34:fontcolor=white@0.85"
        f":x=(w-text_w)/2:y=h*0.74-text_h/2:alpha='{a_c}':enable='gte(t\\,{c0}+0.45)'",
        "fade=in:st=0:d=0.3", f"fade=out:st={total - 0.5:.3f}:d=0.5", "format=yuv420p",
    ]
    grafo.append("[vc]" + ",".join(filtros) + "[v]")
    grafo.append(f"[{k}:a]atrim=duration={total:.4f},asetpts=PTS-STARTPTS,aresample=48000[a]")

    cmd = (["ffmpeg", "-y", "-hide_banner", "-loglevel", "error"] + entradas +
           ["-filter_complex", ";".join(grafo), "-map", "[v]", "-map", "[a]",
            "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-c:a", "aac", "-b:a", "192k",
            "-movflags", "+faststart", SAIDA])
    print(f"planos: {k}  duracao: {total:.2f} s")
    subprocess.run(cmd, check=True)
    print("pronto:", SAIDA)


if __name__ == "__main__":
    main()
