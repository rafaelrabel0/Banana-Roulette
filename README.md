# Banana Roulette

Jogo da **Ape Games** para a matéria Desenvolvimento de Jogos Digitais 2 (6º período).

> Cinco macacos sentados em roda passam uma banana de dinamite de mão em mão. Para passar a bomba,
> é preciso digitar uma sequência de setas antes que o pavio acabe. Quem estiver com ela quando
> explodir perde uma vida. O último macaco na roda vence.

**Equipe:** Yan · Rafael · Vinicius · Oneir · Carleon

---

## Resumo rápido

| O quê | Valor |
|---|---|
| Versão da Unity | **6000.3.24f1** (Unity 6.3). Use exatamente esta |
| Cena que abre o jogo | **`Assets/Scenes/Abertura.unity`** |
| Como baixar | **GitHub Desktop** (ou `git` com Git LFS). **Não use "Download ZIP"** |
| Primeira abertura | Demora de 5 a 15 minutos. É normal |
| Computador | Windows 10/11, 16 GB de memória recomendados |
| Teclas para a apresentação | **F3** no menu (mostra a história de novo) · **F4** na partida (vence na hora e mostra o final) |
| Só quer jogar, sem a Unity? | Baixe o executável do Windows em [Releases](https://github.com/rafaelrabel0/Banana-Roulette/releases/latest) (próximo item) |

---

## 0. Jogar sem a Unity (executável do Windows)

Para apresentar, é o jeito mais seguro: não precisa instalar nada.

1. No navegador, abra <https://github.com/rafaelrabel0/Banana-Roulette/releases/latest>.
2. Em **Assets**, clique em **Banana-Roulette-Windows.zip** para baixar.
3. No Explorador de Arquivos, clique com o botão direito no arquivo baixado → **Extrair tudo...** → **Extrair**.
4. Abra a pasta extraída e dê dois cliques em **`Banana Roulette.exe`**.
   - Se aparecer **"O Windows protegeu o computador"**: clique em **Mais informações** → **Executar assim mesmo**.
     O aviso aparece porque o jogo não tem assinatura digital.

**Deu certo:** aparece o logo da Unity e começa a história, em tela cheia.

**Deu errado:** se a tela azul do aviso foi fechada (em vez de clicar em **Mais informações**), o jogo não abre.
É só dar dois cliques no `.exe` de novo e seguir o passo 4.

- **Alt + Enter** alterna entre janela e tela cheia. **Alt + F4** fecha o jogo (o menu não tem botão de sair).
- Não tire o `.exe` de dentro da pasta: ele precisa da pasta `Banana Roulette_Data` ao lado.

Quem for mexer no projeto, ou quiser mostrar a Unity, segue os itens 1 a 3.

---

## 1. O que instalar (uma vez só)

### 1.1 Unity Hub

1. No navegador, abra <https://unity.com/download>.
2. Clique em **Download for Windows**, rode o instalador e siga até o fim.
3. Abra o **Unity Hub** e entre com uma conta Unity (pode ser criada na hora, é gratuita).

### 1.2 Unity 6000.3.24f1

1. No Unity Hub, clique em **Installs** (barra da esquerda) e depois em **Install Editor** (botão azul, no alto à direita).
2. Procure **6000.3.24f1** na aba **Official releases**.
   - Se não aparecer, clique na aba **Archive** e no link **download archive**. Abre a página
     <https://unity.com/releases/editor/archive>. Ache **6000.3.24f1** e clique no botão **Unity Hub** ao lado.
     O Hub abre sozinho com essa versão selecionada.
3. Na tela de módulos (**Add modules**), não precisa marcar nada a mais. Clique em **Install**.
4. Espere terminar. Dá certo quando a versão aparece na lista de **Installs**.

> Outra versão da Unity (2022, 2023, Unity 6.0) **não serve**: o projeto pede para "atualizar" e pode quebrar.

### 1.3 GitHub Desktop

O projeto guarda os modelos 3D e as imagens com **Git LFS**. O GitHub Desktop baixa esses arquivos sozinho.

1. Abra <https://desktop.github.com> e clique em **Download for Windows**.
2. Instale e entre com a sua conta do GitHub (não precisa ser colaborador: o repositório é público).

---

## 2. Baixar o projeto

### Com o GitHub Desktop (recomendado)

1. No GitHub Desktop: menu **File** → **Clone repository...**
2. Clique na aba **URL** e cole: `https://github.com/rafaelrabel0/Banana-Roulette`
3. Em **Local path**, escolha uma pasta **fora do OneDrive**, por exemplo `C:\Unity\Banana-Roulette`.
4. Clique em **Clone** e espere (menos de 100 MB).
5. Se aparecer a pergunta **"This repository uses Git LFS..."**, clique em **Initialize Git LFS**.

### Pelo terminal (para quem já usa git)

```powershell
git lfs install
git clone https://github.com/rafaelrabel0/Banana-Roulette.git C:\Unity\Banana-Roulette
```

> Com o Git **2.45.1**, o clone mostra `fatal: active post-checkout hook found during git clone` e
> `Clone succeeded, but checkout failed`. É um defeito dessa versão do Git com o Git LFS: os arquivos chegam
> mesmo assim. Para garantir, entre na pasta e rode `git lfs pull`. Atualizar o Git (2.45.2 ou mais nova) acaba com o aviso.

### Como saber se baixou certo

Abra a pasta `C:\Unity\Banana-Roulette\Assets\Resources\Abertura\` no Explorador de Arquivos e veja o
tamanho de **`abertura.glb`**:

- **Certo:** uns **12 MB** (mais de 12.000 KB).
- **Errado:** menos de 1 KB. Os modelos vieram vazios (faltou o Git LFS). Resolva pelo item
  **"Macacos invisíveis"** em [Problemas comuns](#5-problemas-comuns).

> **Por que não "Download ZIP"?** O ZIP do GitHub não traz os arquivos do Git LFS: os modelos chegam
> vazios e o jogo abre sem macacos, sem cenário e cheio de erros.

---

## 3. Abrir no Unity e jogar

1. No **Unity Hub**, clique em **Projects** (barra da esquerda).
2. Clique na seta ao lado de **Add** (alto à direita) → **Add project from disk**.
3. Escolha a pasta **`Banana-Roulette`** (a que tem dentro `Assets`, `Packages` e `ProjectSettings`) e clique em **Add Project**.
4. Na lista, confira que a coluna **Editor Version** mostra **6000.3.24f1**. Clique no nome do projeto para abrir.
5. **Espere.** Na primeira vez a Unity baixa os pacotes (URP, Input System, glTFast) e importa tudo.
   Leva de 5 a 15 minutos. Não feche.
   - Pode aparecer uma janela sobre o **Unity AI / Assistant**: pode fechar, o jogo não usa.
6. Com a Unity aberta, na janela **Project** (embaixo), entre em **Assets** → **Scenes** e dê **dois cliques em `Abertura`**.
   - Não abra `Prototipo` nem `SampleScene`: são cenas antigas.
7. Ajuste a tela de jogo (aba **Game**, no meio):
   - No menu de resolução (onde está escrito **Free Aspect**), escolha **Full HD (1920x1080)** ou **16:9 Aspect**.
   - No menu ao lado do botão de som, escolha **Play Maximized** para o jogo ocupar a janela toda.
   - Confira que o botão **Mute Audio** (alto-falante) está desligado.
8. Clique no **▶ Play** (centro do topo da janela).

**Deu certo:** começa a história (um macaco num caixote, um avião, a bomba), depois a tela
"aperte qualquer tecla" e o menu pintado na frente do caixote.

**Deu errado:** tela rosa, macacos invisíveis ou mensagens vermelhas no **Console** → veja
[Problemas comuns](#5-problemas-comuns).

Para parar o jogo, clique de novo no **▶**.

---

## 4. Como se joga

### Menu (na frente do caixote)

| Opção | O que faz |
|---|---|
| **JOGAR** | Partida contra 4 macacos do computador |
| **TUTORIAL** | Partida guiada, em 8 passos |
| **PERSONAGEM** | Cor do pelo, chapéu, óculos, brinco e cor da bomba |
| **OPÇÕES** | Som, música, tela, idioma (português/inglês), jogar com setas ou W A S D |
| **CRÉDITOS** | Equipe |

No menu: **setas** (ou W/S) andam, **Enter** ou **Espaço** escolhe, o **mouse** também clica. **Esc** volta.

### A partida

1. A bomba começa na sua mão (o seu macaco é o que tem o anel amarelo no chão).
2. Aparece uma **sequência de setas** no meio da tela. Digite na ordem.
3. Terminou a sequência: escolha com **←** ou **→** para quem jogar a bomba.
4. **Errar queima um pedaço do pavio.** O tempo do pavio é secreto: você só vê o quanto já queimou, na bomba e no pavio do topo da tela.
5. Explodiu na sua mão: perde uma **vida** (as bananas no canto de baixo, à esquerda). Cada macaco tem 2.
6. A cada macaco eliminado, a sequência ganha uma seta (começa com 3, vai até 8).
7. Último na roda vence.

### Poderes

De vez em quando, quem está com a bomba recebe um **item amarrado numa bombinha**, com uma sequência própria
de 3 setas ao lado. Digitou essa sequência, pegou o item (cabem até 3 na bolsa, no canto de baixo, à direita).
Se demorar, a bombinha estoura e o item se perde. **Espaço** usa o primeiro item da bolsa.

| Poder | Efeito |
|---|---|
| Vida extra | Ganha uma vida |
| Pavio molhado | O pavio para por 3 segundos |
| Meia sequência | Use com a bomba na mão: corta a sua sequência pela metade |
| Passe relâmpago | Use com a bomba na mão: passa na hora |
| Comandos invertidos | Ataque: troca as teclas de quem está com a bomba |
| Sequência dobrada | Ataque: dobra a sequência de quem está com a bomba |
| Pavio curto | Ataque: queima um pedaço do pavio |
| Névoa | Ataque: esconde a sequência de quem está com a bomba |
| Cola | Ataque: trava quem está com a bomba por 2 segundos |

### Teclas

| Tecla | Onde | O que faz |
|---|---|---|
| **← ↑ → ↓** | Partida | Digita a sequência (ou **W A S D**, se escolher nas opções) |
| **← →** | Partida | Depois da sequência, escolhe para quem passar a bomba |
| **Espaço** | Partida | Usa o primeiro poder da bolsa |
| **1** a **6** | Partida | Manda um emoji (aparece na cabeça do seu macaco) |
| **E** | Partida | Gracinha |
| **Esc** | Partida | Menu da partida (a partida não para) |
| **Enter** | Fim da partida | Nova partida |
| **Enter** ou **Esc** | História e cena final | Pula a cena |

### Fim da partida

- **Você ganhou:** cena final (a última bomba cai no colo do aviador) e o seu macaco comendo banana, com
  **NOVA PARTIDA** e **MENU**.
- **Você perdeu:** **GAME OVER** com uma dinamite queimando. **NOVA PARTIDA**, **ASSISTIR** (ver o resto da
  partida) ou **MENU**. Se ninguém apertar nada, começa outra partida quando o pavio acaba.

### Roteiro sugerido para a apresentação

1. Aperte **▶ Play** e deixe a **história** passar (uns 40 segundos).
2. Abra o **TUTORIAL**: mostra a regra, as vidas, os poderes e os emojis.
3. Volte ao menu (**Esc** → **SAIR DA PARTIDA**) e mostre o **PERSONAGEM**.
4. **JOGAR**: mostre uma rodada, pegue e use um poder.
5. Aperte **F4** para vencer na hora e mostrar a **cena final**.

**Teclas de teste** (só para a apresentação):

- **F3**, no menu: alterna entre "primeira vez" e "já jogou". Em "primeira vez", o JOGAR mostra a história inteira e pergunta se quer o tutorial.
- **F4**, na partida: você vence na hora.

---

## 5. Problemas comuns

| O que aparece | Causa | O que fazer |
|---|---|---|
| **Macacos invisíveis**, cenário vazio, erros com `glTF` ou `.glb` no Console | Os modelos vieram vazios: faltou o Git LFS (ou baixou o ZIP) | Apague a pasta e baixe de novo pelo **GitHub Desktop**. Pelo terminal: `git lfs install` e depois `git lfs pull` dentro da pasta do projeto |
| A Unity pede para **atualizar o projeto** ("Change Editor version?", "Upgrade") | Versão errada da Unity | Instale a **6000.3.24f1** (item 1.2) e, no Hub, escolha essa versão na coluna **Editor Version** |
| Janela **"Enter Safe Mode?"** | Erro de código ao abrir, quase sempre por versão errada ou modelos faltando | Clique em **Ignore**, confira a versão e o Git LFS. Se continuar, menu **Assets** → **Reimport All** |
| **Tela toda rosa** | Os pacotes ainda não terminaram de baixar | Espere a barra de progresso (canto de baixo, à direita) acabar. Se continuar, feche e abra o projeto de novo |
| O jogo abre na **cena errada** (cápsulas coloridas, sem história) | Abriu `Prototipo` ou `SampleScene` | **Assets** → **Scenes** → dois cliques em **`Abertura`** |
| **Sem som** | Botão **Mute Audio** ligado na aba **Game** | Clique no alto-falante da aba **Game** para desligar |
| **Lento** ou travando | Memória do computador | Feche navegador e outros programas. Use **16:9 Aspect** em vez de uma resolução maior |
| A **história não aparece** de novo | O jogo lembra que você já jogou | No menu, aperte **F3** |
| `active post-checkout hook found during git clone` ao clonar pelo terminal | Defeito do Git 2.45.1 com o Git LFS | Os arquivos chegam mesmo assim. Rode `git lfs pull` dentro da pasta para garantir, ou use o GitHub Desktop |
| "Internal build system error" no Console | Faltou memória para compilar | Feche outros programas, feche e abra a Unity |

---

## 6. Como o projeto é organizado

- **Uma cena só:** `Assets/Scenes/Abertura.unity`. A história, o menu, a partida e o tutorial rodam nela. A partida é
  montada por código (`GameBootstrap`) por cima da floresta da abertura.
- **Modelos 3D:** arquivos `.glb` em `Assets/Resources/Abertura/` (a cena da história) e `Assets/Resources/Jogo/`
  (macaco, bomba, itens, aviador, banana). Foram feitos numa prévia em three.js, fora da Unity, e entram pelo pacote
  **glTFast**.
- **Visual retrô:** shader `Assets/Resources/Shaders/BananaRetro.shader` e `Assets/Scripts/Visual/VisualRetro.cs`
  (pixel aparente, faces chapadas e contorno).
- **Som:** fabricado por código (`Assets/Scripts/Abertura/SomRetro.cs`), sem arquivos de áudio.
- **Números do jogo** (macacos, pavio, setas, bots): `Assets/Resources/TuningConfig.asset`. Mudanças feitas com o jogo
  rodando **continuam valendo** depois de parar.
- **Scripts:** `Assets/Scripts/` (regra da partida), `Assets/Scripts/Jogo3D/` (macacos, poderes, telas da partida),
  `Assets/Scripts/Abertura/` (história, menu, opções).
- **Pacotes:** Universal Render Pipeline 17.3, Input System 1.20, glTFast 6.21.

O histórico técnico, passo a passo, está em [DESENVOLVIMENTO.md](DESENVOLVIMENTO.md).

### Gerar um executável (opcional)

Para rodar sem a Unity aberta: menu **File** → **Build Profiles** → **Windows** → **Build**, e escolha uma pasta vazia
fora do projeto. Abre com dois cliques em `Banana Roulette.exe`.
