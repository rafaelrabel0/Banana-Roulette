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

## Comercial de 30 s (versão com música única)

- A trilha é uma música só, composta por código: `python compoe-musica.py musica-comercial.wav`
  (120 batidas por minuto; o estrondo cai em 24 s, junto com a explosão). O som do jogo não entra no comercial.
- As cenas de poderes e de personagem vêm de uma segunda gravação, com outro roteiro:

  ```powershell
  & "C:\caminho\Banana Roulette.exe" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -popupwindow -gravar-vitrine "C:\pasta\vitrine1"
  ```

  Ela abre a tela de PERSONAGEM, troca pelo, chapéu, óculos, brinco e cor da bomba, e depois usa poderes na partida.
- Os planos dessas cenas ficam em `vitrine.py`, ao lado das gravações (exemplo: `vitrine-exemplo.py`).
- Montar: `python -X utf8 monta-comercial.py "Comercial 30s.mp4"`. O script recusa se a soma dos planos não der 900 quadros (30 s).
