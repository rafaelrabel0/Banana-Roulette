"""Trilha do comercial de 30 s do Banana Roulette: uma musica so, continua, em estilo chiptune (como o som do jogo).

120 batidas por minuto: 1 batida = 0,5 s, 1 compasso = 2 s, 30 s = 60 batidas. Os cortes do comercial caem em
batidas, e os momentos fortes da musica casam com a imagem:
    0,0 a 2,5 s  percussao de selva + pancada do carimbo da Ape Games em 1,0 s
    2,5 a 4,0 s  logo do jogo: prato + acorde + arpejo subindo
    4,0 a 6,0 s  "parece banana": melodia brincalhona
    6,0 a 8,0 s  "e dinamite": tremolo + subida, pancada em 8,0 s
    8,0 a 22  s  tema da partida (La menor): bateria, baixo, melodia, arpejos
   22,0 a 24  s  virada de caixa + subida
   24,0 s        ESTRONDO (explosao do macaco)
   25,0 a 27,5 s tema de vitoria (Do maior)
   27,5 a 30  s  acorde final, cartela
Uso: python compoe-musica.py saida.wav
"""
import sys
import wave
import numpy as np

SR = 44100
BPM = 120
BEAT = 60.0 / BPM          # 0,5 s
DUR = 30.0
N = int(SR * DUR)
L = np.zeros(N)
R = np.zeros(N)
rng = np.random.default_rng(7)


def f(midi):
    return 440.0 * 2 ** ((midi - 69) / 12.0)


NOTAS = {'C': 0, 'C#': 1, 'D': 2, 'D#': 3, 'E': 4, 'F': 5, 'F#': 6, 'G': 7, 'G#': 8, 'A': 9, 'A#': 10, 'B': 11}


def m(nome):
    """'A4' -> numero MIDI."""
    n, o = nome[:-1], int(nome[-1])
    return 12 * (o + 1) + NOTAS[n]


def env(n, a=0.005, d=0.05, s=0.6, r=0.05):
    t = np.arange(n) / SR
    dur = n / SR
    e = np.ones(n) * s
    e[t < a] = t[t < a] / a
    dm = (t >= a) & (t < a + d)
    e[dm] = 1 - (1 - s) * (t[dm] - a) / d
    rm = t > dur - r
    e[rm] *= np.clip((dur - t[rm]) / r, 0, 1)
    return e


def osc(tipo, freq, n, duty=0.5, vib=0.0):
    t = np.arange(n) / SR
    if vib:
        fase = 2 * np.pi * np.cumsum(freq * (1 + 0.006 * np.sin(2 * np.pi * 5.5 * t))) / SR
        ph = (fase / (2 * np.pi)) % 1.0
    else:
        ph = (freq * t) % 1.0
    if tipo == 'quad':
        return np.where(ph < duty, 1.0, -1.0)
    if tipo == 'tri':
        return 4 * np.abs(ph - 0.5) - 1
    if tipo == 'sen':
        return np.sin(2 * np.pi * ph)
    if tipo == 'serra':
        return 2 * ph - 1
    raise ValueError(tipo)


def poe(sinal, inicio_s, vol=1.0, pan=0.0):
    i = int(inicio_s * SR)
    if i >= N:
        return
    j = min(N, i + len(sinal))
    s = sinal[: j - i] * vol
    L[i:j] += s * (1 - max(0, pan))
    R[i:j] += s * (1 + min(0, pan))


def nota(tipo, nome, inicio_b, dur_b, vol, pan=0.0, duty=0.5, a=0.005, d=0.06, s=0.55, r=0.04, vib=False):
    n = int(dur_b * BEAT * SR)
    if n <= 0:
        return
    poe(osc(tipo, f(m(nome)), n, duty, vib) * env(n, a, d, s, r), inicio_b * BEAT, vol, pan)


def ruido(n):
    return rng.uniform(-1, 1, n)


def passa_baixa(x, corte):
    a = np.exp(-2 * np.pi * corte / SR)
    y = np.zeros_like(x)
    acc = 0.0
    for k in range(len(x)):
        acc = (1 - a) * x[k] + a * acc
        y[k] = acc
    return y


def passa_alta(x, corte):
    return x - passa_baixa(x, corte)


# ------------------------------------------------------------------ bateria
def bumbo(b, vol=0.9):
    n = int(0.22 * SR)
    t = np.arange(n) / SR
    freq = 45 + 110 * np.exp(-t * 28)
    s = np.sin(2 * np.pi * np.cumsum(freq) / SR) * np.exp(-t * 14)
    poe(s, b * BEAT, vol)


def caixa(b, vol=0.45):
    n = int(0.16 * SR)
    t = np.arange(n) / SR
    s = passa_alta(ruido(n), 900) * np.exp(-t * 22) * 0.9 + np.sin(2 * np.pi * 190 * t) * np.exp(-t * 30) * 0.5
    poe(s, b * BEAT, vol, pan=0.05)


def chimbal(b, vol=0.16, aberto=False):
    n = int((0.12 if aberto else 0.035) * SR)
    t = np.arange(n) / SR
    s = passa_alta(ruido(n), 6000) * np.exp(-t * (18 if aberto else 90))
    poe(s, b * BEAT, vol, pan=-0.25)


def prato(b, vol=0.35, dur=1.6):
    n = int(dur * SR)
    t = np.arange(n) / SR
    s = passa_alta(ruido(n), 3500) * np.exp(-t * 2.6)
    poe(s, b * BEAT, vol, pan=0.2)


def bongo(b, alto=True, vol=0.32):
    n = int(0.12 * SR)
    t = np.arange(n) / SR
    base = 340 if alto else 230
    freq = base * (1 + 0.5 * np.exp(-t * 60))
    s = np.sin(2 * np.pi * np.cumsum(freq) / SR) * np.exp(-t * 32)
    poe(s, b * BEAT, vol, pan=0.35 if alto else -0.35)


def pancada_madeira(b, vol=0.8):
    """o "TOC" do carimbo: madeira + baque grave."""
    n = int(0.25 * SR)
    t = np.arange(n) / SR
    s = np.sin(2 * np.pi * 820 * t) * np.exp(-t * 45) * 0.7 + passa_baixa(ruido(n), 2500) * np.exp(-t * 60) * 0.8
    s += np.sin(2 * np.pi * np.cumsum(60 + 80 * np.exp(-t * 20)) / SR) * np.exp(-t * 10)
    poe(s, b * BEAT, vol)


def estrondo(b, vol=1.0):
    n = int(1.6 * SR)
    t = np.arange(n) / SR
    s = passa_baixa(ruido(n), 700) * np.exp(-t * 2.4) * 1.3
    s += np.sin(2 * np.pi * np.cumsum(28 + 90 * np.exp(-t * 6)) / SR) * np.exp(-t * 2.0) * 1.1
    s += passa_alta(ruido(n), 2500) * np.exp(-t * 7) * 0.35
    poe(s, b * BEAT, vol)


def subida(b0, b1, vol=0.18):
    """ruido que abre e sobe de volume (tensao)."""
    n = int((b1 - b0) * BEAT * SR)
    t = np.linspace(0, 1, n)
    s = passa_alta(ruido(n), 1500) * t ** 2
    poe(s, b0 * BEAT, vol)
    freq = 200 * (1 + 3 * t ** 2)
    q = np.where((np.cumsum(freq) / SR) % 1.0 < 0.5, 1.0, -1.0) * t ** 1.5
    poe(q, b0 * BEAT, vol * 0.55)


# ------------------------------------------------------------------ 0 a 2,5 s: selva + carimbo
for k in range(10):                       # batidas 0 a 5, colcheias
    b = k * 0.5
    if k % 4 in (0, 3):
        bongo(b, alto=(k % 2 == 0), vol=0.22 + 0.02 * k)
    chimbal(b + 0.25, vol=0.06 + 0.008 * k)
nota('tri', 'A2', 0, 5, 0.22, a=0.6, d=0.2, s=0.9, r=0.3)
nota('tri', 'E3', 0, 5, 0.12, a=0.8, d=0.2, s=0.9, r=0.3)
pancada_madeira(2.0)                      # 1,0 s: o carimbo bate na tampa

# ------------------------------------------------------------------ 2,5 a 4,0 s: logo do jogo
prato(5.0, 0.32)
bumbo(5.0)
for nome in ('A3', 'C4', 'E4', 'A4'):
    nota('quad', nome, 5.0, 1.5, 0.07, duty=0.25, d=0.3, s=0.3, r=0.2)
for i, nome in enumerate(('A4', 'C5', 'E5', 'A5', 'C6', 'E6')):
    nota('quad', nome, 6.5 + i * 0.25, 0.25, 0.08, duty=0.125, d=0.05, s=0.4, r=0.03, pan=0.15)

# ------------------------------------------------------------------ 4 a 6 s: "parece banana"
banana = [('E5', 0.5), ('G5', 0.5), ('A5', 0.5), ('G5', 0.5), ('E5', 0.5), ('D5', 0.5), ('C5', 0.5), ('D5', 0.5)]
b = 8.0
for nome, du in banana:
    nota('quad', nome, b, du * 0.6, 0.11, duty=0.125, d=0.05, s=0.3, r=0.03, pan=0.1)
    b += du
for k in range(4):
    nota('tri', 'A2' if k < 2 else 'F2', 8 + k, 0.5, 0.3, d=0.1, s=0.5, r=0.05)
    chimbal(8 + k + 0.5, 0.1)
    bongo(8 + k + 0.75, alto=k % 2 == 0, vol=0.2)

# ------------------------------------------------------------------ 6 a 8 s: "e dinamite"
for k in range(16):
    nota('quad', 'E4' if k % 2 == 0 else 'F4', 12 + k * 0.25, 0.25, 0.06 + 0.004 * k, duty=0.25, d=0.02, s=0.8, r=0.01)
nota('tri', 'E2', 12, 4, 0.3, a=0.05, s=0.9, r=0.05)
subida(12, 16, 0.2)
for k in range(8):
    caixa(14 + k * 0.25, 0.12 + 0.03 * k)

# ------------------------------------------------------------------ 8 a 22 s: tema da partida (La menor)
acordes = [('A', ['A3', 'C4', 'E4']), ('F', ['F3', 'A3', 'C4']), ('G', ['G3', 'B3', 'D4']), ('E', ['E3', 'G#3', 'B3']),
           ('A', ['A3', 'C4', 'E4']), ('F', ['F3', 'A3', 'C4']), ('E', ['E3', 'G#3', 'B3'])]
graves = {'A': 'A2', 'F': 'F2', 'G': 'G2', 'E': 'E2'}
melodia = [
    [('A4', 1), ('C5', .5), ('E5', .5), ('D5', 1), ('C5', .5), ('A4', .5)],
    [('C5', .5), ('C5', .5), ('A4', .5), ('C5', .5), ('F5', 1), ('E5', 1)],
    [('D5', .5), ('B4', .5), ('G4', .5), ('B4', .5), ('D5', 1), ('G5', 1)],
    [('E5', .5), ('G#4', .5), ('B4', .5), ('E5', .5), ('D5', 1), ('B4', 1)],
    [('A5', 1), ('C6', .5), ('E6', .5), ('D6', 1), ('C6', .5), ('A5', .5)],
    [('C6', .5), ('C6', .5), ('A5', .5), ('C6', .5), ('F6', 1), ('E6', 1)],
    [('E6', 1.5), ('D6', .5), ('B5', .5), ('G#5', .5), ('E5', 1)],
]
for c, (cifra, notas3) in enumerate(acordes):
    b0 = 16 + 4 * c
    # bateria
    for k in range(4):
        if k in (0, 2):
            bumbo(b0 + k)
        if k in (1, 3):
            caixa(b0 + k)
        chimbal(b0 + k, 0.1)
        chimbal(b0 + k + 0.5, 0.17, aberto=(k == 3))
    bumbo(b0 + 3.5, 0.6)
    if c % 2 == 1:
        bongo(b0 + 2.75, True, 0.18)
        bongo(b0 + 3.25, False, 0.18)
    # baixo: colcheias, raiz / oitava / quinta
    raiz = m(graves[cifra])
    padrao = [0, 0, 12, 0, 7, 0, 12, 7]
    for k, salto in enumerate(padrao):
        n = int(0.5 * BEAT * SR * 0.9)
        poe(osc('tri', f(raiz + salto), n) * env(n, 0.003, 0.05, 0.6, 0.02), (b0 + k * 0.5) * BEAT, 0.42)
    # acorde de fundo (pulsado), mais forte da metade para frente
    for k in range(4):
        for nome in notas3:
            nota('quad', nome, b0 + k + 0.5, 0.35, 0.03 if c < 4 else 0.04, duty=0.5, d=0.05, s=0.4, r=0.03, pan=-0.2)
    # melodia com eco
    b = b0
    for nome, du in melodia[c]:
        nota('quad', nome, b, du * 0.92, 0.10, duty=0.25, a=0.004, d=0.08, s=0.55, r=0.04, vib=du >= 1, pan=0.12)
        nota('quad', nome, b + 0.75, du * 0.92, 0.035, duty=0.25, a=0.004, d=0.08, s=0.55, r=0.04, pan=-0.3)
        b += du
    # arpejo brilhante na segunda metade (poderes, personagem)
    if c >= 4:
        for k in range(16):
            nome = notas3[k % 3]
            alto = nome[:-1] + str(int(nome[-1]) + 2)
            nota('quad', alto, b0 + k * 0.25, 0.2, 0.035, duty=0.125, d=0.03, s=0.4, r=0.02, pan=0.35)

# ------------------------------------------------------------------ 22 a 24 s: virada
for k in range(4):
    caixa(44 + k * 0.5, 0.22)
for k in range(8):
    caixa(46 + k * 0.25, 0.2 + 0.03 * k)
nota('tri', 'E2', 44, 4, 0.3, a=0.02, s=0.9, r=0.02)
subida(44, 48, 0.24)

# ------------------------------------------------------------------ 24 s: ESTRONDO
estrondo(48.0)
bumbo(48.0, 1.0)
prato(48.0, 0.4, 2.0)

# ------------------------------------------------------------------ 25 a 27,5 s: vitoria (Do maior)
vitoria = [('C5', .5), ('E5', .5), ('G5', .5), ('C6', .5), ('A5', .5), ('F5', .5), ('G5', 1), ('E5', .5), ('C5', .5)]
b = 50.0
for nome, du in vitoria:
    nota('quad', nome, b, du * 0.9, 0.11, duty=0.25, d=0.06, s=0.55, r=0.04, pan=0.1)
    nota('quad', nome, b + 0.75, du * 0.9, 0.03, duty=0.25, d=0.06, s=0.55, r=0.04, pan=-0.3)
    b += du
for k, gr in enumerate(['C3', 'C3', 'F2', 'F2', 'G2']):
    nota('tri', gr, 50 + k, 0.45, 0.4, d=0.05, s=0.6, r=0.03)
    nota('tri', gr[:-1] + str(int(gr[-1]) + 1), 50 + k + 0.5, 0.45, 0.3, d=0.05, s=0.6, r=0.03)
    bumbo(50 + k, 0.7)
    caixa(50 + k + 0.5, 0.25)
    chimbal(50 + k + 0.25, 0.12)
    chimbal(50 + k + 0.75, 0.12)

# ------------------------------------------------------------------ 27,5 a 30 s: acorde final
prato(55.0, 0.38, 2.5)
bumbo(55.0, 0.9)
for nome in ('C3', 'G3', 'C4', 'E4', 'G4', 'C5'):
    nota('quad' if nome[-1] in '45' else 'tri', nome, 55.0, 5.0, 0.07 if nome[-1] in '45' else 0.3,
         duty=0.25, a=0.005, d=0.4, s=0.45, r=1.2)
for i, nome in enumerate(('C5', 'E5', 'G5', 'C6')):
    nota('quad', nome, 55.5 + i * 0.25, 0.4, 0.06, duty=0.125, d=0.1, s=0.3, r=0.1, pan=0.3)

# ------------------------------------------------------------------ mixagem
mix = np.stack([L, R], axis=1)
mix = np.tanh(mix * 1.1)                       # saturacao leve, segura os picos
fim = np.linspace(1, 0, int(0.5 * SR))
mix[-len(fim):] *= fim[:, None]
mix /= max(1e-9, np.abs(mix).max()) / 0.89     # pico em -1 dB
dados = (mix * 32767).astype('<i2')

saida = sys.argv[1] if len(sys.argv) > 1 else 'musica-comercial.wav'
with wave.open(saida, 'wb') as w:
    w.setnchannels(2)
    w.setsampwidth(2)
    w.setframerate(SR)
    w.writeframes(dados.tobytes())
print('musica:', saida, f'{N / SR:.2f} s')
