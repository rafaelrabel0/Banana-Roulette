"""Monta o comercial de 30 s do Banana Roulette a partir da gravacao feita dentro do jogo.

Cada plano = um trecho da gravacao (quadros a 30 por segundo) com o proprio som do jogo.
Textos por cima em Arial Black amarelo com contorno escuro (o mesmo estilo do "VOCE GANHOU").
Uso:  python monta-comercial.py  [pasta-da-gravacao]  [arquivo-de-saida]
"""
import subprocess
import sys

G = sys.argv[1] if len(sys.argv) > 1 else "C:/Users/Rafael/Documents/Unity/Banana-Roulette-Videos/gravacao1"
SAIDA = sys.argv[2] if len(sys.argv) > 2 else "C:/Users/Rafael/Documents/Unity/Banana-Roulette-Entrega/Banana Roulette - Comercial 30s.mp4"
FPS = 30
FONTE = "C\\:/Windows/Fonts/ariblk.ttf"
AMARELO, CONTORNO, CAIXOTE = "0xFFD23F", "0x1E0F0C", "0xB4844C"

# (primeiro quadro, quantos quadros). Planos de 3 s; alguns tem dois cortes de 1,5 s.
PARTES = [
    (735, 90),               # 1  macaco sonha com banana
    (1105, 90),              # 2  aviador fuma e joga a bituca
    (1265, 45), (1385, 45),  # 3  a bituca acende o pavio / o macaco entra em panico
    (1475, 90),              # 4  a bomba cai na roda
    (6752, 90),              # 5  digita a sequencia e passa a bomba
    (3420, 90),              # 6  explosao
    (6842, 90),              # 7  poder usado (aviso na tela)
    (7255, 45), (7395, 45),  # 8  aviador rindo / encarando a camera
    (7560, 90),              # 9  macaco comendo banana
]
CARTELA = (7655, 90)         # 10 cartela final, sobre o macaco comendo (desfocado)

# (inicio s, fim s, linhas de texto). Tempos no comercial montado.
TEXTOS = [
    (0.4, 3.0, ["PARECE BANANA..."]),
    (6.6, 9.0, ["...MAS E DINAMITE!"]),
    (12.4, 15.0, ["DIGITE A SEQUENCIA", "E PASSE A BOMBA"]),
    (15.2, 18.0, ["ANTES QUE EXPLODA!"]),
    (18.2, 21.0, ["USE PODERES", "CONTRA OS AMIGOS"]),
    (24.3, 27.0, ["SEJA O ULTIMO NA RODA"]),
]
TITULO_NA_RODA = (9.4, 12.0)  # "BANANA ROULETTE" grande sobre a bomba caindo na roda


def esc(texto):
    return texto.replace(":", "\\:").replace("'", "\\'")


def acentua(texto):
    # o filtro aceita UTF-8; escrevo sem acento acima so por seguranca do terminal
    trocas = {"E DINAMITE": "É DINAMITE", "SEQUENCIA": "SEQUÊNCIA", "ULTIMO": "ÚLTIMO"}
    for a, b in trocas.items():
        texto = texto.replace(a, b)
    return texto


def texto_animado(ini, fim, linhas, tamanho=104, y_base="h*0.70"):
    filtros = []
    alfa = f"if(lt(t-{ini}\\,0.18)\\,(t-{ini})/0.18\\,if(gt(t\\,{fim}-0.15)\\,({fim}-t)/0.15\\,1))"
    for i, linha in enumerate(linhas):
        y = f"{y_base}+{i}*{int(tamanho * 1.15)}-{int((len(linhas) - 1) * tamanho * 0.575)}"
        filtros.append(
            f"drawtext=fontfile='{FONTE}':text='{esc(acentua(linha))}':fontsize={tamanho}:fontcolor={AMARELO}"
            f":borderw=9:bordercolor={CONTORNO}:shadowx=7:shadowy=7:shadowcolor=0x000000@0.55"
            f":x=(w-text_w)/2:y={y}-text_h/2:alpha='{alfa}':enable='between(t\\,{ini}\\,{fim})'"
        )
    return filtros


def main():
    entradas, rotulos = [], []
    for i, (q0, n) in enumerate(PARTES + [CARTELA]):
        entradas += ["-framerate", str(FPS), "-start_number", str(q0), "-t", f"{n / FPS:.4f}", "-i", f"{G}/q%05d.jpg"]
        entradas += ["-ss", f"{q0 / FPS:.4f}", "-t", f"{n / FPS:.4f}", "-i", f"{G}/audio.wav"]
    grafo = []
    k = len(PARTES)
    for i, (q0, n) in enumerate(PARTES + [CARTELA]):
        dur = n / FPS
        v, a = 2 * i, 2 * i + 1
        extra = ""
        if i == k:  # cartela: fundo desfocado e escurecido
            extra = ",gblur=sigma=26,eq=brightness=-0.32:saturation=0.8"
        grafo.append(f"[{v}:v]scale=1920:1080,setsar=1,fps={FPS},trim=end_frame={n},setpts=PTS-STARTPTS{extra}[v{i}]")
        grafo.append(f"[{a}:a]aresample=48000,atrim=duration={dur:.4f},asetpts=PTS-STARTPTS,"
                     f"afade=in:st=0:d=0.02,afade=out:st={dur - 0.03:.4f}:d=0.03[a{i}]")
    pares = "".join(f"[v{i}][a{i}]" for i in range(k + 1))
    grafo.append(f"{pares}concat=n={k + 1}:v=1:a=1[vc][ac]")

    total = sum(n for _, n in PARTES + [CARTELA]) / FPS
    filtros = []
    for ini, fim, linhas in TEXTOS:
        filtros += texto_animado(ini, fim, linhas)
    ti, tf = TITULO_NA_RODA
    filtros += texto_animado(ti, tf, ["BANANA ROULETTE"], tamanho=150, y_base="h*0.40")
    c0 = total - CARTELA[1] / FPS
    alfa_c = f"if(lt(t-{c0}\\,0.35)\\,(t-{c0})/0.35\\,1)"
    filtros += [
        f"drawtext=fontfile='{FONTE}':text='BANANA ROULETTE':fontsize=160:fontcolor={AMARELO}:borderw=10:bordercolor={CONTORNO}"
        f":shadowx=8:shadowy=8:shadowcolor=0x000000@0.6:x=(w-text_w)/2:y=h*0.36-text_h/2:alpha='{alfa_c}':enable='gte(t\\,{c0})'",
        f"drawtext=fontfile='{FONTE}':text='Um jogo Ape Games':fontsize=56:fontcolor=white:borderw=4:bordercolor={CONTORNO}"
        f":x=(w-text_w)/2:y=h*0.53-text_h/2:alpha='{alfa_c}':enable='gte(t\\,{c0}+0.2)'",
        f"drawtext=fontfile='{FONTE}':text='{esc('Jogue agora no Windows')}':fontsize=50:fontcolor={CAIXOTE}:borderw=4:bordercolor={CONTORNO}"
        f":x=(w-text_w)/2:y=h*0.64-text_h/2:alpha='{alfa_c}':enable='gte(t\\,{c0}+0.35)'",
        f"drawtext=fontfile='{FONTE}':text='{esc('github.com/rafaelrabel0/Banana-Roulette')}':fontsize=34:fontcolor=white@0.85"
        f":x=(w-text_w)/2:y=h*0.74-text_h/2:alpha='{alfa_c}':enable='gte(t\\,{c0}+0.5)'",
    ]
    filtros += ["fade=in:st=0:d=0.35", f"fade=out:st={total - 0.6:.3f}:d=0.6", "format=yuv420p"]
    grafo.append("[vc]" + ",".join(filtros) + "[v]")
    grafo.append(f"[ac]afade=in:st=0:d=0.3,afade=out:st={total - 1.0:.3f}:d=1.0,loudnorm=I=-16:TP=-1.5:LRA=11[a]")

    cmd = (["ffmpeg", "-y", "-hide_banner", "-loglevel", "error"] + entradas +
           ["-filter_complex", ";".join(grafo), "-map", "[v]", "-map", "[a]",
            "-c:v", "libx264", "-preset", "slow", "-crf", "18", "-c:a", "aac", "-b:a", "192k", "-ar", "48000",
            "-movflags", "+faststart", SAIDA])
    print(f"planos: {k + 1}  duracao: {total:.2f} s")
    subprocess.run(cmd, check=True)
    print("pronto:", SAIDA)


if __name__ == "__main__":
    main()
