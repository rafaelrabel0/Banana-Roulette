#!/bin/bash
# Monta o video de gameplay a partir da gravacao feita dentro do jogo (GravacaoDeGameplay.cs):
# cartela de abertura (3 s) + a gravacao inteira, com o som do jogo, fade no comeco e no fim.
set -e
G="${1:-C:/Users/Rafael/Documents/Unity/Banana-Roulette-Videos/gravacao1}"
SAIDA="${2:-C:/Users/Rafael/Documents/Unity/Banana-Roulette-Entrega/Banana Roulette - Gameplay.mp4}"
FONTE="C\\:/Windows/Fonts/ariblk.ttf"
QUADROS=$(ls "$G" | grep -c '\.jpg$')
DUR=$(python -c "print($QUADROS/30)")
FIM=$(python -c "print(max(0,$QUADROS/30-1.5))")
echo "quadros: $QUADROS  duracao: $DUR s"
ffmpeg -y -hide_banner -loglevel error \
  -f lavfi -i "color=c=0x0B1D15:s=1920x1080:r=30:d=3" \
  -f lavfi -i "anullsrc=r=48000:cl=stereo:d=3" \
  -framerate 30 -i "$G/q%05d.jpg" \
  -i "$G/audio.wav" \
  -filter_complex "\
[0:v]drawtext=fontfile='$FONTE':text='BANANA ROULETTE':fontsize=120:fontcolor=0xFFD23F:borderw=8:bordercolor=0x1E0F0C:x=(w-text_w)/2:y=(h-text_h)/2-60,\
drawtext=fontfile='$FONTE':text='Gameplay':fontsize=56:fontcolor=white:x=(w-text_w)/2:y=(h/2)+60,\
drawtext=fontfile='$FONTE':text='Ape Games':fontsize=36:fontcolor=0xB4844C:x=(w-text_w)/2:y=(h/2)+150,\
fade=in:st=0:d=0.6,fade=out:st=2.5:d=0.5,format=yuv420p[cart];\
[2:v]scale=1920:1080,fade=in:st=0:d=0.5,fade=out:st=$FIM:d=1.5,format=yuv420p[jogo];\
[3:a]afade=in:st=0:d=0.5,afade=out:st=$FIM:d=1.5[som];\
[cart][1:a][jogo][som]concat=n=2:v=1:a=1[v][a]" \
  -map "[v]" -map "[a]" -c:v libx264 -preset medium -crf 20 -c:a aac -b:a 192k -movflags +faststart "$SAIDA"
echo "pronto: $SAIDA"
