# Vídeos do Banana Roulette

Os vídeos de entrega (gameplay e comercial de 30 s) saem de uma gravação feita **dentro do jogo**,
sem programa de captura de tela.

1. Gere o executável (README do projeto, "Gerar um executável").
2. Grave, com o jogo jogando sozinho (piloto automático) e o som do próprio jogo:

   ```powershell
   & "C:\caminho\Banana Roulette.exe" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -popupwindow -gravar-gameplay "C:\pasta\gravacao1"
   ```

   Sai um JPG por quadro (30 por segundo), `audio.wav` e `marcas.txt` (o quadro de cada momento:
   história, explosões, poderes, etapas da vitória). Leva uns 2 minutos de relógio por minuto de vídeo.
   Código: `Assets/Scripts/Jogo3D/GravacaoDeGameplay.cs`.
3. Monte (precisa do ffmpeg e do Python):

   ```bash
   bash monta-gameplay.sh "C:/pasta/gravacao1" "Gameplay.mp4"
   python -X utf8 monta-comercial.py "C:/pasta/gravacao1" "Comercial 30s.mp4"
   ```

   Os quadros de cada plano do comercial estão no topo do `monta-comercial.py`: se a gravação mudar,
   escolha os novos pelo `marcas.txt`.
