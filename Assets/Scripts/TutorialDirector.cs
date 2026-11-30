using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BananaRoulette
{
    /// <summary>
    /// Tutorial dirigido. Nao usa o GameManager: roda o proprio roteiro com os
    /// mesmos macacos, banana e HUD, porque cada passo precisa acontecer na hora
    /// certa — inclusive a explosao e o erro.
    ///
    /// O roteiro ensina uma coisa por vez, cada uma com a sua animacao e com o jogador apertando as teclas:
    ///   1. "este e voce": o macaco olha para tras e acena
    ///   2. a roda e o macaco do fundo
    ///   3. a dinamite cai no colo: susto, e o pavio la em cima
    ///   4. a fila de teclas e passar para o lado
    ///   5. uma explosao de proposito: as duas vidas (bananas ao lado e no canto), as dos outros
    ///   6. poderes: o objeto amarrado numa dinamite, a fila propria que se faz ANTES da principal
    ///   7. um poder de ajuda (vida extra, em si mesmo) e um de ataque (cola, em quem esta com a bomba)
    ///   8. emojis (1 a 6) e gracinha (E)
    /// </summary>
    public class TutorialDirector : MonoBehaviour
    {
        private TuningConfig _config;
        private List<MonkeySlot> _slots;
        private List<TurnSolver> _solvers;
        private BananaCarrier _banana;
        private HudController _hud;
        private FuseTimer _fuse;
        private CameraShake _shake;
        private Light _flashLight;

        private Image _speechBox;
        private Text _speech;
        private Text _prompt;
        private Text _burnPopup;
        private GameObject _endButtons;

        private int _holderIndex;
        /// <summary>Com quem a bomba esta (os emojis usam).</summary>
        public int HolderIndex { get { return _holderIndex; } }
        /// <summary>O macaco do fundo, que joga as bombas e os poderes.</summary>
        public MacacoVisual Lancador;
        private bool _missedThisStep;
        private bool _passed;
        private ArrowDirection _chosenSide;
        private int _progress;
        private bool _lendo;   // lendo as falas antes de jogar: o pavio para em um terco
        private bool _naVez;   // digitando a sequencia: o pavio nao chega ao fim

        static string T(string pt, string en) { return Loc.Current == Language.Portuguese ? pt : en; }
        static string Teclas { get { return GameSettings.UseLetters ? "W A S D" : T("as setas", "the arrow keys"); } }
        static string Lados { get { return GameSettings.UseLetters ? "A / D" : T("seta para a esquerda ou para a direita", "left or right arrow"); } }

        public void Setup(TuningConfig config, List<MonkeySlot> slots, List<TurnSolver> solvers,
            BananaCarrier banana, HudController hud, FuseTimer fuse, CameraShake shake,
            Light flashLight, Transform canvas)
        {
            _config = config;
            _slots = slots;
            _solvers = solvers;
            _banana = banana;
            _hud = hud;
            _fuse = fuse;
            _shake = shake;
            _flashLight = flashLight;

            BuildUi(canvas);
            StartCoroutine(RunTutorial());
        }

        // ------------------------------------------------------------------
        // Interface do tutorial
        // ------------------------------------------------------------------

        private void BuildUi(Transform canvas)
        {
            _speechBox = UiFactory.CreatePanel(canvas, "TutorialBox", new Color(0.02f, 0.09f, 0.06f, 0.94f));
            // no topo, logo abaixo do pavio: e para la que a fala aponta
            UiFactory.Anchor(_speechBox, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(1080f, 216f));

            _speech = UiFactory.CreateText(_speechBox.transform, "Speech", "", 31,
                TextAnchor.MiddleCenter, Color.white);
            UiFactory.Anchor(_speech, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(1020f, 156f));
            _speech.horizontalOverflow = HorizontalWrapMode.Wrap;

            _prompt = UiFactory.CreateText(_speechBox.transform, "Prompt", "", 23,
                TextAnchor.MiddleCenter, Palette.BananaYellow);
            UiFactory.Anchor(_prompt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(1020f, 32f));

            // Abaixo do contador de macacos, que mora no mesmo canto.
            var title = UiFactory.CreateText(canvas, "TutTitle", "", 28,
                TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.55f));
            UiFactory.Anchor(title, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(34f, -76f), new Vector2(500f, 40f));
            title.text = Loc.Get("tut.title");

            // no canto de cima: embaixo ficam os rostos, as bananas e os poderes
            var skip = UiFactory.CreateText(canvas, "TutSkip", "", 24,
                TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.6f));
            UiFactory.Anchor(skip, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 1f), new Vector2(34f, -112f), new Vector2(400f, 34f));
            skip.text = Loc.Get("tut.skip");

            // Aviso flutuante de pavio queimado, no centro alto.
            _burnPopup = UiFactory.CreateText(canvas, "BurnPopup", "", 44,
                TextAnchor.MiddleCenter, Palette.DynamiteRed);
            UiFactory.Anchor(_burnPopup, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(900f, 60f));
            _burnPopup.text = "";

            BuildEndButtons(canvas);
        }

        private void BuildEndButtons(Transform canvas)
        {
            _endButtons = new GameObject("TutEnd", typeof(RectTransform));
            _endButtons.transform.SetParent(canvas, false);
            UiFactory.Anchor(_endButtons.GetComponent<RectTransform>(),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 258f), new Vector2(900f, 80f));

            Text playLabel, menuLabel;

            var play = UiFactory.CreateButton(_endButtons.transform, "PlayNow", Loc.Get("tut.done"),
                new Vector2(340f, 66f), 30, Palette.BananaYellow,
                new Color32(0x24, 0x18, 0x0A, 0xFF), out playLabel);
            UiFactory.Anchor(play, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(-180f, 0f), new Vector2(340f, 66f));
            play.onClick.AddListener(() => AppEntry.GoTo(AppEntry.Screen.Game));

            var menu = UiFactory.CreateButton(_endButtons.transform, "BackMenu", Loc.Get("tut.menu"),
                new Vector2(340f, 66f), 30, new Color32(0x25, 0x3A, 0x2E, 0xFF), Color.white,
                out menuLabel);
            UiFactory.Anchor(menu, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(180f, 0f), new Vector2(340f, 66f));
            menu.onClick.AddListener(() => AppEntry.GoTo(AppEntry.Screen.Menu));

            _endButtons.SetActive(false);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                AppEntry.GoTo(AppEntry.Screen.Menu);
                return;
            }

            if (_fuse != null && _banana != null)
            {
                float burned = _fuse.IsRunning || _fuse.Remaining < _fuse.Total
                    ? _fuse.BurnedFraction
                    : 0f;

                _banana.UpdateFuseVisual(burned);
                if (_hud != null && _hud.TopFuse != null) _hud.TopFuse.SetProgress(burned);
                MonkeySlot.Tensao = burned;
                MusicaRetro.Perigo = burned * 0.7f;

                // Enquanto ele le, o pavio queima de verdade, mas para em um terco: tem de sobrar tempo para jogar.
                if (_lendo && _fuse.IsRunning && _fuse.BurnedFraction >= 1f / 3f) _fuse.Stop();
                // E na vez dele o pavio nunca chega ao fim: aqui e para aprender, nao para perder.
                if (_naVez && _fuse.IsRunning && _fuse.Remaining < 4f) _fuse.Stop();
            }

            if (_prompt != null && !string.IsNullOrEmpty(_prompt.text))
            {
                float a = 0.55f + Mathf.Abs(Mathf.Sin(Time.time * 3f)) * 0.45f;
                _prompt.color = new Color(Palette.BananaYellow.r, Palette.BananaYellow.g,
                    Palette.BananaYellow.b, a);
            }
        }

        // ------------------------------------------------------------------
        // Roteiro
        // ------------------------------------------------------------------

        private IEnumerator RunTutorial()
        {
            _hud.SetAliveCount(_slots.Count, _config.monkeyCount);
            _hud.SetEscHint("");
            _holderIndex = -1;
            MusicaRetro.Tocar(MusicaRetro.Clima.Jogo);
            _banana.gameObject.SetActive(false);
            _speechBox.gameObject.SetActive(false);
            yield return new WaitForSeconds(1.4f); // a camera chegando
            _speechBox.gameObject.SetActive(true);

            // ---- 1. este e voce ----
            if (_slots[0].Visual != null) _slots[0].Visual.Tocar("tchau");
            SomRetro.Grito(520f, 780f, 0.12f, 0.35f, 0.3f); SomRetro.Grito(600f, 900f, 0.12f, 0.35f, 0.5f);
            yield return SayText(T("Este é você! O macaco de costas, em cima do círculo amarelo. (Ele acabou de dar um tchau.)",
                                   "This is you! The monkey with its back to you, on the yellow circle. (It just waved.)"));

            // ---- 2. a roda ----
            for (int i = 1; i < _slots.Count; i++) StartCoroutine(PulaDepois(_slots[i], 0.25f * i));
            if (Lancador != null) Lancador.Tocar("vence");
            yield return SayText(T("Você está numa roda com outros quatro macacos. Lá no fundo, encostado nos caixotes, está o macaco que achou as dinamites.",
                                   "You sit in a circle with four other monkeys. At the back, by the crates, is the monkey who found the dynamite."));

            // ---- 3. a dinamite cai no colo ----
            yield return LancadorJoga(_slots[0]);
            if (_slots[0].Visual != null) _slots[0].Visual.Tocar("susto");
            SomRetro.Grito(700f, 1100f, 0.25f, 0.5f);
            _fuse.StartFuse(48f);
            if (_hud.TopFuse != null) _hud.TopFuse.ResetFuse();
            _lendo = true;
            yield return SayText(T("Ele jogou uma dinamite acesa no seu colo! O cordão lá em cima é o pavio: está queimando agora. Quando ele acaba, a bomba estoura na mão de quem estiver com ela.",
                                   "He threw a lit dynamite into your lap! The cord up top is the fuse: it is burning right now. When it runs out, the bomb blows up in whoever is holding it."));

            // ---- 4. a fila de teclas e passar para o lado ----
            yield return SayText(T("Para se livrar dela, aperte a fila de teclas que aparece no meio da roda, uma por uma, da esquerda para a direita, usando " + Teclas + ". Errar queima um pedaço do pavio.",
                                   "To get rid of it, press the row of keys that shows up in the middle of the circle, one by one, left to right, using " + Teclas + ". A mistake burns a chunk of fuse."));
            _lendo = false;
            _fuse.Resume();
            _naVez = true;
            yield return PlayerTurn(null, 3, false);
            _naVez = false;
            _fuse.Stop();
            yield return SayText(T("Isso! Agora a bomba é problema do vizinho. Ela vai passando de mão em mão e o pavio não para.",
                                   "That's it! The bomb is now your neighbour's problem. It goes from hand to hand and the fuse never stops."));

            // ---- 5. uma explosao de proposito: as vidas ----
            _fuse.Resume();
            yield return BotsPassam(2);
            _fuse.Stop();
            yield return SayText(T("Agora ela vai voltar para você. Desta vez NÃO aperte nada: deixe estourar, de propósito, para ver o que acontece.",
                                   "Now it is coming back to you. This time DO NOT press anything: let it blow up, on purpose, to see what happens."));
            yield return PassTo(0);
            _hud.SetStatus(T("DEIXE ESTOURAR", "LET IT BLOW"), Palette.DynamiteRed);
            SpeakText(T("Não aperte nada...", "Do not press anything..."));
            _prompt.text = "";
            _fuse.Resume();
            yield return new WaitForSeconds(1.6f);
            _fuse.Burn(_fuse.Remaining + 1f);
            yield return EstouraSemSair(0);
            yield return SayText(T("Você tinha duas vidas: as duas bananas ao seu lado. Perdeu uma. Ele pisou nela e sobrou a casca.",
                                   "You had two lives: the two bananas beside you. You lost one. He stomped on it and only the peel is left."));
            for (int i = 1; i < _slots.Count; i++) StartCoroutine(PulaDepois(_slots[i], 0.2f * i));
            yield return SayText(T("As suas bananas também aparecem no canto de baixo, à esquerda, em cima dos rostos de quem ainda está na roda. Cada macaco tem as dele, ao lado. Quem perde a última sai da roda.",
                                   "Your bananas also show at the bottom left, above the faces of who is still in the circle. Every monkey has its own, beside it. Lose the last one and you are out."));

            // ---- 6. poderes: como chegam e como se pega ----
            yield return SayText(T("O jogo também tem poderes. De vez em quando o macaco do fundo joga um objeto amarrado numa banana de dinamite para quem está com a bomba.",
                                   "The game also has power-ups. Now and then the monkey at the back throws an object tied to a dynamite stick to whoever holds the bomb."));
            _banana.gameObject.SetActive(true);
            yield return LancadorJoga(_slots[0]);
            _fuse.StartFuse(48f);
            if (_hud.TopFuse != null) _hud.TopFuse.ResetFuse();
            _lendo = true;
            CaixaEmbaixo(true); // a fila do poder aparece no alto: a fala desce para nao tampar
            yield return SayText(T("Vai aparecer uma segunda fila de teclas, em cima da sua. Faça PRIMEIRO a fila do poder. Se você começar pela da bomba, errar ou demorar, a bombinha dele estoura: não tira vida, mas o poder se perde.",
                                   "A second row of keys will show up above yours. Do the power-up row FIRST. If you start with the bomb row, miss or take too long, its little bomb blows up: no life lost, but the power-up is gone."));
            yield return PegaPoder(PowerUp.VidaExtra);

            // ---- 7a. um poder de ajuda, em si mesmo ----
            yield return EsperaEspaco(T("Pegou! Ele desamarrou a banana e jogou a bombinha longe. O poder fica guardado atrás de você e aparece no canto de baixo, à direita. Esta banana é VIDA EXTRA, um poder de AJUDA: vale para você. Aperte ESPAÇO para usar.",
                                        "Got it! He untied the banana and threw the little bomb away. The power-up sits behind you and shows at the bottom right. This banana is EXTRA LIFE, a HELP power-up: it works on you. Press SPACE to use it."),
                                      T("ESPAÇO para usar o poder", "SPACE to use the power-up"));
            UsaPoder(_slots[0], _slots[0], T("VOCÊ USOU VIDA EXTRA!", "YOU USED EXTRA LIFE!"));
            _slots[0].GanhaVida();
            _hud.SetLives(_slots[0].Lives);
            yield return new WaitForSeconds(0.8f);
            yield return SayText(T("A banana voltou: duas vidas de novo. Você pode guardar até três poderes. O ESPAÇO sempre usa o primeiro que serve na hora.",
                                   "The banana is back: two lives again. You can keep up to three power-ups. SPACE always uses the first one that works right now."));

            // ---- 7b. um poder de ataque, em outro macaco ----
            SpeakText(T("Lá vem outro. Pegue este também: fila do poder primeiro.", "Here comes another. Grab this one too: power-up row first."));
            _prompt.text = "";
            yield return PegaPoder(PowerUp.Cola);
            SpeakText(T("Guardado! Agora passe a bomba para o lado.", "Stored! Now pass the bomb along."));
            _lendo = false;
            _fuse.Resume();
            _naVez = true;
            yield return PlayerTurn(null, 3, false);
            _naVez = false;
            _fuse.Stop();
            yield return EsperaEspaco(T("A bomba está com outro macaco. O frasco de cola é um poder de ATAQUE: vai em quem está com a bomba, e só funciona quando ela NÃO está com você. Aperte ESPAÇO.",
                                        "Another monkey has the bomb. The glue bottle is an ATTACK power-up: it hits whoever holds the bomb, and only works when the bomb is NOT with you. Press SPACE."),
                                      T("ESPAÇO para usar o poder", "SPACE to use the power-up"));
            UsaPoder(_slots[0], _slots[_holderIndex], T("VOCÊ USOU COLA EM MACACO ", "YOU USED GLUE ON MONKEY ") + (_holderIndex + 1) + "!");
            yield return new WaitForSeconds(1.2f);
            yield return SayText(T("As mãos dele grudaram: dois segundos sem conseguir apertar nada. Os outros macacos também pegam poderes e também atacam você.",
                                   "His hands are stuck: two seconds unable to press anything. The other monkeys grab power-ups too, and they attack you as well."));

            // ---- 8. emojis e gracinha ----
            CaixaEmbaixo(false);
            SpeakText(T("Por último: as carinhas no canto de cima, à direita, são os seus emojis. Aperte uma tecla de 1 a 6 para mandar um.",
                        "Last thing: the faces at the top right are your emojis. Press a key from 1 to 6 to send one."));
            _prompt.text = T("1 a 6 para mandar um emoji", "1 to 6 to send an emoji");
            yield return EsperaTecla(k => k.digit1Key.wasPressedThisFrame || k.digit2Key.wasPressedThisFrame || k.digit3Key.wasPressedThisFrame ||
                                          k.digit4Key.wasPressedThisFrame || k.digit5Key.wasPressedThisFrame || k.digit6Key.wasPressedThisFrame ||
                                          k.numpad1Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame ||
                                          k.numpad4Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame || k.numpad6Key.wasPressedThisFrame);
            yield return new WaitForSeconds(1.2f);
            SpeakText(T("O balão sai com a sua cara: a cor do pelo e os acessórios que você escolheu em PERSONAGEM. Agora aperte E para fazer uma gracinha.",
                        "The balloon has your face: the fur colour and accessories you picked in CHARACTER. Now press E to do a little act."));
            _prompt.text = T("E para a gracinha", "E for the act");
            yield return EsperaTecla(k => k.eKey.wasPressedThisFrame);
            yield return new WaitForSeconds(1.5f);

            yield return SayText(T("Depois de cada explosão o pavio fica mais curto e a fila de teclas, mais comprida.",
                                   "After each explosion the fuse gets shorter and the row of keys gets longer."));
            SpeakText(T("O último macaco na roda vence. Boa sorte!", "The last monkey in the circle wins. Good luck!"));

            _hud.ClearTurnVisuals();
            _hud.SetStatus("", Color.white);
            _prompt.text = "";
            _endButtons.SetActive(true);
        }

        // Nos passos dos poderes a caixa de fala vai para a parte de baixo da tela, mais estreita (entre os rostos e os
        // poderes guardados), porque a fila de teclas do poder aparece no alto, bem onde ela ficava.
        private void CaixaEmbaixo(bool embaixo)
        {
            var caixa = _speechBox.rectTransform;
            Vector2 tamanho = embaixo ? new Vector2(880f, 200f) : new Vector2(1080f, 216f);
            caixa.anchorMin = caixa.anchorMax = caixa.pivot = new Vector2(0.5f, embaixo ? 0f : 1f);
            caixa.anchoredPosition = new Vector2(0f, embaixo ? 22f : -196f);
            caixa.sizeDelta = tamanho;
            _speech.rectTransform.sizeDelta = new Vector2(tamanho.x - 60f, tamanho.y - 60f);
            _prompt.rectTransform.sizeDelta = new Vector2(tamanho.x - 60f, 32f);
            _speech.fontSize = embaixo ? 27 : 31;
        }

        private IEnumerator PulaDepois(MonkeySlot quem, float espera)
        {
            yield return new WaitForSeconds(espera);
            quem.Acertou();
        }

        // O macaco do fundo vira para quem vai receber e joga a bomba de frente (igual a partida).
        private IEnumerator LancadorJoga(MonkeySlot alvo)
        {
            _banana.gameObject.SetActive(true);
            _banana.UpdateFuseVisual(0f);
            if (Lancador == null || Lancador.PontoMaco == null)
            {
                _banana.transform.position = alvo.HandPosition + Vector3.up * 14f;
                alvo.Receber();
                yield return _banana.FlyTo(alvo, 0.45f);
            }
            else
            {
                Transform corpo = Lancador.transform;
                Vector3 rumo = alvo.transform.position - corpo.position; rumo.y = 0f;
                Quaternion de = corpo.rotation, ate = Quaternion.LookRotation(rumo);
                _banana.SeguirPonto(Lancador.PontoMaco);
                Lancador.Laco("segura1");
                yield return new WaitForSeconds(0.9f);
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.3f) { corpo.rotation = Quaternion.Slerp(de, ate, t * t * (3f - 2f * t)); yield return null; }
                corpo.rotation = ate;
                Lancador.Laco("olhando");
                Lancador.Tocar("jogaFrente");
                alvo.Receber();
                SomRetro.Grito(820f, 520f, 0.25f, 0.4f);
                SomRetro.Ruido(0.5f, 0.16f, 800f, "bandpass", 0.15f);
                yield return new WaitForSeconds(0.17f);
                _banana.SeguirPonto(null);
                yield return _banana.FlyTo(alvo, 1.0f, 6.5f);
            }
            _banana.SnapTo(alvo);
            _holderIndex = alvo.Index;
            alvo.SetHolding(true);
        }

        // Os bots passam a bomba entre si algumas vezes, sem explodir.
        private IEnumerator BotsPassam(int vezes)
        {
            for (int pass = 0; pass < vezes; pass++)
            {
                _hud.SetStatus(Loc.Format("game.holder", _holderIndex + 1), Color.white);
                yield return new WaitForSeconds(1.1f);
                int next = NextIndex(_holderIndex, ArrowDirection.Right);
                if (next == 0) next = NextIndex(next, ArrowDirection.Right); // pula o jogador
                yield return PassTo(next);
            }
            _hud.SetStatus(Loc.Format("game.holder", _holderIndex + 1), Color.white);
            yield return new WaitForSeconds(0.6f);
        }

        // A bomba estoura, mas quem estava com ela so perde uma vida e continua na roda (cai, levanta e pisa na banana).
        private IEnumerator EstouraSemSair(int index)
        {
            var victim = _slots[index];
            _hud.ClearTurnVisuals();
            _banana.gameObject.SetActive(false);
            victim.SetHolding(false);
            _holderIndex = -1;
            if (_shake != null) _shake.Shake(0.45f, 0.55f);
            Explosao.Criar(victim.HandPosition, 1f);
            SomRetro.Ruido(0.7f, 0.7f, 180f, "lowpass");
            SomRetro.Tom(90f, 0.5f, "sine", 0.6f, 35f);
            if (_flashLight != null) StartCoroutine(Flash(victim.HandPosition));
            if (_hud.TopFuse != null) StartCoroutine(_hud.TopFuse.Explode());
            victim.PerdeVida();
            victim.Chamuscar();
            _hud.SetLives(victim.Lives);
            _hud.SetStatus(T("VOCÊ PERDEU UMA VIDA", "YOU LOST A LIFE"), Palette.DynamiteRed);
            _fuse.Stop();
            yield return new WaitForSeconds(2.4f); // cair, levantar e pisar na banana
        }

        // O macaco do fundo joga o objeto de um poder para a frente do jogador, que precisa fazer a fila dele antes
        // da fila da bomba. Se perder (comecou pela da bomba, errou ou demorou), a bombinha estoura e vem outro.
        private IEnumerator PegaPoder(PowerUp qual)
        {
            var solver = _solvers[0] as PlayerInputHandler;
            if (solver == null) { _slots[0].Bolsa.Add(qual); yield break; }
            float esc = _slots[0].Visual != null ? _slots[0].Visual.transform.localScale.x : 0.25f;
            _lendo = true; // o pavio da bomba fica parado em um terco: aqui o assunto e o poder

            while (true)
            {
                var sequence = SequenceGenerator.Generate(3);
                var doPoder = SequenceGenerator.Generate(3);
                if (doPoder[0] == sequence[0]) doPoder[0] = (ArrowDirection)(((int)doPoder[0] + 1) % 4);

                // o objeto voa do macaco do fundo ate a frente do jogador
                GameObject item = ItemPoder.Criar(qual, null, esc * 1.25f);
                Vector3 chao = _slots[0].transform.position + _slots[0].transform.forward * 1.8f; chao.y = 0f;
                Vector3 de = chao + Vector3.up * 8f;
                if (Lancador != null && Lancador.PontoMaco != null)
                {
                    Vector3 rumo = chao - Lancador.transform.position; rumo.y = 0f;
                    Lancador.transform.rotation = Quaternion.LookRotation(rumo);
                    Lancador.Tocar("jogaFrente");
                    de = Lancador.PontoMaco.position;
                }
                SomRetro.Ruido(0.35f, 0.12f, 900f, "bandpass", 0.1f);
                for (float t = 0f; t < 1f && item != null; t += Time.deltaTime / 0.75f)
                {
                    Vector3 q = Vector3.Lerp(de, chao, t); q.y += Mathf.Sin(t * Mathf.PI) * 5f;
                    item.transform.position = q; item.transform.Rotate(0f, 500f * Time.deltaTime, 0f);
                    yield return null;
                }
                if (item != null) item.transform.position = chao;

                bool pegou = false, perdeu = false;
                _hud.SetStatus(T("FILA DO PODER PRIMEIRO", "POWER-UP ROW FIRST"), new Color(0.45f, 0.92f, 1f));
                _hud.ShowSequence(sequence, false);
                _hud.ShowPowerUp(PowerUps.Nome(qual), doPoder);
                solver.ClearListeners();
                solver.OnPowerUpHit += n => { _hud.PowerUpHit(n); _slots[0].Acertou(); };
                solver.OnPowerUpGot += () => pegou = true;
                solver.OnPowerUpLost += () => perdeu = true;
                solver.OnArrowHit += n => perdeu = true;   // comecou pela fila da bomba
                solver.OnArrowMissed += () => perdeu = true;
                solver.BeginTurn(sequence, -1);
                solver.Oferecer(doPoder);

                float prazo = Time.time + 12f;
                while (!pegou && !perdeu && Time.time < prazo) yield return null;
                solver.EndTurn();
                solver.ClearListeners();
                _hud.HidePowerUp();
                _hud.ClearTurnVisuals();

                if (pegou)
                {
                    SomRetro.Tom(784f, 0.08f, "square", 0.08f); SomRetro.Tom(1175f, 0.16f, "square", 0.08f, 0f, 0.09f);
                    if (item != null) Destroy(item);
                    _slots[0].Bolsa.Add(qual);
                    StartCoroutine(JogaBombinha(qual, chao, esc));
                    _hud.SetStatus(T("PODER GUARDADO", "POWER-UP STORED"), new Color(0.45f, 0.92f, 1f));
                    yield break;
                }

                // perdeu: a bombinha estoura sem dano e o macaco do fundo joga outro
                if (item != null) { Explosao.Criar(item.transform.position + Vector3.up * 0.3f, 0.3f); Destroy(item); }
                SomRetro.Ruido(0.25f, 0.3f, 300f, "lowpass");
                yield return SayText(T("A bombinha do poder estourou e ele se perdeu. Não tirou vida. Vamos de novo: faça a fila DE CIMA primeiro, sem errar.",
                                       "The power-up's little bomb blew up and it is gone. No life lost. Let's try again: do the TOP row first, without a miss."));
            }
        }

        private IEnumerator JogaBombinha(PowerUp qual, Vector3 de, float esc)
        {
            GameObject bombinha = ItemPoder.Criar(qual, null, esc * 1.25f, ItemPoder.Parte.SoBombinha);
            if (bombinha == null) yield break;
            Vector3 ate = de + (-_slots[0].transform.right - _slots[0].transform.forward * 0.55f).normalized * 9f; ate.y = 0.3f;
            for (float t = 0f; t < 1f && bombinha != null; t += Time.deltaTime / 0.6f)
            {
                Vector3 q = Vector3.Lerp(de, ate, t); q.y += Mathf.Sin(t * Mathf.PI) * 4f;
                bombinha.transform.position = q; bombinha.transform.Rotate(0f, 0f, 900f * Time.deltaTime);
                yield return null;
            }
            if (bombinha == null) yield break;
            Explosao.Criar(ate, 0.35f);
            SomRetro.Ruido(0.35f, 0.3f, 220f, "lowpass");
            Destroy(bombinha);
        }

        // Tira o primeiro poder da bolsa de quem usa e toca a cena dele.
        private void UsaPoder(MonkeySlot quem, MonkeySlot alvo, string aviso)
        {
            if (quem.Bolsa.Count == 0) return;
            PowerUp p = quem.Bolsa[0];
            quem.Bolsa.RemoveAt(0);
            bool ataque = PowerUps.EhAtaque(p);
            _hud.SetStatus(aviso, ataque ? Palette.DynamiteRed : new Color(0.45f, 0.92f, 1f));
            if (ataque) { SomRetro.Tom(520f, 0.09f, "sawtooth", 0.1f, 260f); SomRetro.Tom(390f, 0.14f, "sawtooth", 0.1f, 190f, 0.1f); }
            else { SomRetro.Tom(660f, 0.08f, "square", 0.08f); SomRetro.Tom(880f, 0.08f, "square", 0.08f, 0f, 0.09f); SomRetro.Tom(1320f, 0.14f, "square", 0.08f, 0f, 0.18f); }
            StartCoroutine(CenasDePoder.Tocar(this, p, quem, alvo, _banana, _shake));
        }

        // Mostra uma fala e espera o Espaco, com um lembrete proprio (o Espaco aqui FAZ alguma coisa, nao so avanca).
        private IEnumerator EsperaEspaco(string fala, string lembrete)
        {
            SpeakText(fala);
            _prompt.text = lembrete;
            yield return null;
            yield return EsperaTecla(k => k.spaceKey.wasPressedThisFrame);
            _prompt.text = "";
        }

        private IEnumerator EsperaTecla(Func<Keyboard, bool> apertou)
        {
            yield return null; // nao aproveita o toque que trouxe ate aqui
            while (true)
            {
                var k = Keyboard.current;
                if (k != null && apertou(k)) yield break;
                yield return null;
            }
        }

        /// <summary>
        /// Um turno do jogador de verdade, com o PlayerInputHandler real.
        /// Se <paramref name="requireMiss"/>, o passo so avanca quando ele errar
        /// de proposito — e o erro cobra pavio, na frente dele.
        /// </summary>
        private IEnumerator PlayerTurn(string speechKey, int length, bool requireMiss)
        {
            var solver = _solvers[0] as PlayerInputHandler;
            if (solver == null) yield break;

            var sequence = SequenceGenerator.Generate(length);

            if (speechKey != null) Speak(speechKey);
            else SpeakText(T("Sua vez! Aperte a primeira tecla da fila, a que está amarela.", "Your turn! Press the first key in the row, the yellow one."));
            _prompt.text = "";
            _hud.SetStatus(Loc.Get("game.yourturn"), Palette.BananaYellow);
            _hud.ShowSequence(sequence, false);

            _missedThisStep = false;
            _passed = false;
            _progress = 0;

            solver.ClearListeners();
            solver.OnArrowHit += progress =>
            {
                _progress = progress;
                _hud.RegisterHit(progress);
                _slots[0].Acertou();
                if (speechKey == null && progress < length)
                    SpeakText(T("Boa! Agora a próxima. Faltam " + (length - progress) + ".", "Nice! Now the next one. " + (length - progress) + " to go."));

                // No passo do erro, acertar nao serve: pede de novo.
                if (requireMiss && !_missedThisStep) Speak("tut.wrongonpurpose");
            };
            solver.OnArrowMissed += () =>
            {
                _missedThisStep = true;
                _progress = 0;
                OnMiss();
                if (speechKey == null)
                    SpeakText(T("Errou a tecla! Olhe lá em cima: o pavio queimou um pedaço. A fila recomeça do início.", "Wrong key! Look up there: the fuse burned a chunk. The row starts over."));
            };
            solver.OnPassChosen += side => { _chosenSide = side; _passed = true; };

            solver.BeginTurn(sequence, -1);

            if (requireMiss)
            {
                // Se ele acertar a sequencia inteira sem errar, o turno reinicia
                // com uma sequencia nova. Sem isto o tutorial travava esperando
                // um erro que nao viria mais depois da escolha de lado.
                while (!_missedThisStep)
                {
                    if (solver.IsChoosingSide)
                    {
                        solver.EndTurn();
                        sequence = SequenceGenerator.Generate(length);
                        _hud.ShowSequence(sequence, false);
                        Speak("tut.wrongonpurpose");
                        solver.BeginTurn(sequence, -1);
                    }
                    yield return null;
                }

                solver.EndTurn();
                solver.ClearListeners();
                yield break;
            }

            bool hintShown = false;
            while (!_passed)
            {
                if (!hintShown && solver.IsChoosingSide)
                {
                    if (speechKey != null) Speak("tut.5");
                    else SpeakText(T("Fila completa! Agora escolha para quem jogar: " + Lados + ".", "Row complete! Now pick who gets it: " + Lados + "."));
                    _hud.ShowSideChoice(true);
                    hintShown = true;
                }
                yield return null;
            }

            solver.EndTurn();
            solver.ClearListeners();
            _hud.ShowSideChoice(false);

            yield return PassTo(NextIndex(_holderIndex, _chosenSide));
        }

        private void OnMiss()
        {
            _slots[_holderIndex].FlashError();
            StartCoroutine(_banana.Fumble(_config.errorLockoutSeconds));

            _fuse.Burn(_config.errorFusePenaltySeconds);
            _banana.FlashBurn();
            if (_hud.TopFuse != null) _hud.TopFuse.FlashBurn();
            if (_shake != null) _shake.Shake(0.2f, 0.16f);

            _hud.FlashMiss();
            StartCoroutine(BurnPopup());
        }

        private IEnumerator BurnPopup()
        {
            _burnPopup.text = Loc.Get("tut.fuseburn");

            float t = 0f;
            var rect = _burnPopup.GetComponent<RectTransform>();
            Vector2 home = new Vector2(0f, 160f);

            while (t < 1.1f)
            {
                t += Time.deltaTime;
                float k = t / 1.1f;
                rect.anchoredPosition = home + new Vector2(0f, k * 46f);
                _burnPopup.color = new Color(Palette.DynamiteRed.r, Palette.DynamiteRed.g,
                    Palette.DynamiteRed.b, 1f - k);
                yield return null;
            }

            _burnPopup.text = "";
            rect.anchoredPosition = home;
        }

        private IEnumerator PassTo(int target)
        {
            _slots[_holderIndex].SetHolding(false);
            _slots[_holderIndex].Arremessar(_slots[target].transform.position);
            _slots[target].Receber();
            _holderIndex = target;
            _slots[target].SetHolding(true);
            _hud.ClearTurnVisuals();
            yield return _banana.FlyTo(_slots[target], _config.passFlightSeconds);
        }

        /// <summary>
        /// Os bots passam entre si ate o roteiro decidir que o pavio acabou.
        /// A explosao e forcada para cair num bot, nunca no jogador: aqui o
        /// objetivo e mostrar a regra, nao derrotar quem esta aprendendo.
        /// </summary>
        private IEnumerator BotsPlayUntilBoom()
        {
            for (int pass = 0; pass < 3; pass++)
            {
                _hud.SetStatus(Loc.Format("game.holder", _holderIndex + 1), Color.white);
                yield return new WaitForSeconds(1.15f);

                int next = NextIndex(_holderIndex, pass % 2 == 0 ? ArrowDirection.Right : ArrowDirection.Left);
                if (next == 0) next = NextIndex(next, ArrowDirection.Right); // pula o jogador
                yield return PassTo(next);
            }

            _hud.SetStatus(Loc.Format("game.holder", _holderIndex + 1), Color.white);
            yield return new WaitForSeconds(0.9f);

            // Fim do pavio, na hora marcada pelo roteiro.
            _fuse.Burn(_fuse.Remaining + 1f);
            yield return Explode(_holderIndex);
        }

        private IEnumerator Explode(int index)
        {
            var victim = _slots[index];

            _hud.ClearTurnVisuals();
            _banana.gameObject.SetActive(false);

            if (_shake != null) _shake.Shake(0.45f, 0.55f);
            Explosao.Criar(victim.HandPosition, 1f);
            SomRetro.Ruido(0.7f, 0.7f, 180f, "lowpass");
            SomRetro.Tom(90f, 0.5f, "sine", 0.6f, 35f);
            if (_flashLight != null) StartCoroutine(Flash(victim.HandPosition));
            if (_hud.TopFuse != null) StartCoroutine(_hud.TopFuse.Explode());

            victim.Explode();
            _hud.SetStatus(Loc.Format("game.exploded", index + 1), Palette.DynamiteRed);
            _hud.SetAliveCount(CountAlive(), _config.monkeyCount);

            yield return new WaitForSeconds(1.3f);
        }

        private IEnumerator Flash(Vector3 position)
        {
            _flashLight.transform.position = position;
            _flashLight.enabled = true;

            float t = 0f;
            while (t < 0.35f)
            {
                t += Time.deltaTime;
                _flashLight.intensity = Mathf.Lerp(28f, 0f, t / 0.35f);
                yield return null;
            }

            _flashLight.enabled = false;
        }

        // ------------------------------------------------------------------
        // Falas
        // ------------------------------------------------------------------

        private void Speak(string key)
        {
            _speech.text = Loc.Get(key);
        }

        private void SpeakText(string text)
        {
            _speech.text = text;
        }

        private IEnumerator SayText(string text)
        {
            SpeakText(text);
            _prompt.text = Loc.Get("tut.next");
            yield return null; // evita consumir o mesmo toque duas vezes seguidas
            var keyboard = Keyboard.current;
            while (keyboard == null || !keyboard.spaceKey.wasPressedThisFrame)
            {
                keyboard = Keyboard.current;
                yield return null;
            }
            _prompt.text = "";
        }

        private IEnumerator Say(string key, bool waitForSpace = true)
        {
            Speak(key);

            if (!waitForSpace)
            {
                _prompt.text = "";
                yield break;
            }

            _prompt.text = Loc.Get("tut.next");

            // Evita consumir o mesmo toque duas vezes seguidas.
            yield return null;

            var keyboard = Keyboard.current;
            while (keyboard == null || !keyboard.spaceKey.wasPressedThisFrame)
            {
                keyboard = Keyboard.current;
                yield return null;
            }

            _prompt.text = "";
        }

        // ------------------------------------------------------------------

        private int NextIndex(int from, ArrowDirection side)
        {
            int step = side == ArrowDirection.Right ? 1 : -1;
            int count = _slots.Count;

            for (int i = 1; i < count; i++)
            {
                int index = ((from + step * i) % count + count) % count;
                if (_slots[index].IsAlive) return index;
            }

            return from;
        }

        private int CountAlive()
        {
            int count = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].IsAlive) count++;
            }
            return count;
        }
    }
}
