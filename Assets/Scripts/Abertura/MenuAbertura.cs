using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BananaRoulette
{
    /// <summary>
    /// Menu inicial em 3D, na propria cena de abertura. Os caixotes nao se mexem: so a camera anda.
    ///
    ///   espera   -> clique: o carimbo bate na tampa do caixote principal (logo do estudio)
    ///   titulo   -> camera desce para a frente do caixote (logo do jogo)
    ///   menu     -> frente do caixote da esquerda: JOGAR, OPCOES, TUTORIAL, CREDITOS
    ///   opcoes   -> costas do mesmo caixote; cada item abre a pagina na tampa do caixote de tras
    ///   creditos -> escritos no chao
    ///   cena     -> JOGAR: a abertura toca e, no fim, comeca a partida (cena Prototipo)
    ///
    /// Posicoes de camera e areas de clique vem de Resources/Abertura/menu.json, exportado da previa.
    /// Os numeros de la estao no eixo do three.js; aqui o X e espelhado (funcao V).
    /// </summary>
    public class MenuAbertura : MonoBehaviour
    {
        public AberturaPlayer tocador;
        public Camera cam;

        enum Modo { Espera, Carimbo, Titulo, Menu, Opcoes, Pagina, Personagem, Creditos, Cena, Fim }

        [Serializable] class FrenteJ { public OpcJ[] normal; public OpcJ[] primeira; }

        [Serializable] class CamJ { public string nome; public float[] p; public float[] o; public float f = 32f; }
        [Serializable] class OpcJ { public string nome; public float[] r; }
        [Serializable]
        class DadosJ
        {
            public CamJ[] cams; public OpcJ[] menu; public OpcJ[] opcoes;
            public float[] caixote; public float[] esquerda; public float tampaY = 6.54f; public float[] creditos;
        }

        // Na primeira vez o carimbo bate; voltando da partida, o menu abre direto.
        static bool jaCarimbou;

        /// <summary>Ligado por quem sai de uma partida: o menu nasce na tela do titulo ("aperte qualquer tecla"), com a camera ja na logo.</summary>
        public static bool EntrarNoTitulo;

        DadosJ d;
        Modo modo = Modo.Espera, modoAnt = Modo.Espera, origem = Modo.Menu;
        float relogio, camFov = 32f, fimEm = -1f;
        Vector3 camPos, camOlhar;
        int sel, selO;
        bool arcoAtivo, arcoIda; float arcoK;

        Transform caixote, carimbo, seta;
        Material matTampa, matPagina, matCreditos;
        Texture texLisa, texEstudio;
        // faces pintadas que mudam com o idioma: [0] portugues (a que veio no .glb), [1] ingles (Resources)
        Material matFrente, matOpcoes, matLateral;
        readonly Texture[] texFrente = new Texture[2], texOpcoes = new Texture[2], texLateral = new Texture[2], texCreditos = new Texture[2], texTampa = new Texture[2];
        Renderer creditos;
        Text dica, letreiro;
        Canvas tela;
        PaginaOpcoes pagina;
        bool pronto;

        // O mundo (a raiz do modelo da abertura) esta encolhido e girado para a roda cair no centro da partida.
        // V = ponto dado no eixo da previa (three.js, X espelhado); W = ponto dado no eixo da Unity antes de encolher.
        Transform mundo;
        float e = 1f; // quanto o mundo encolheu
        Vector3 V(float x, float y, float z) { return mundo.TransformPoint(new Vector3(-x, y, z)); }
        Vector3 V(float[] a) { return mundo.TransformPoint(new Vector3(-a[0], a[1], a[2])); }
        Vector3 W(Vector3 p) { return mundo.TransformPoint(p); }
        static float Suave(float k) { k = Mathf.Clamp01(k); return k * k * (3f - 2f * k); }
        static float Seg(float r, float a, float b) { return Mathf.Clamp01((r - a) / (b - a)); }

        /// <summary>O dono da cena. A partida usa para tocar o final da historia quando o jogador vence.</summary>
        public static MenuAbertura Atual { get; private set; }

        void Awake()
        {
            Atual = this;
            GameSettings.Load();
            d = JsonUtility.FromJson<DadosJ>(Resources.Load<TextAsset>("Abertura/menu").text);
            if (tocador == null) tocador = GetComponent<AberturaPlayer>();
            if (cam == null) cam = Camera.main;
            tocador.tocarAoIniciar = false;
            tocador.controlaCamera = false;
            // a abertura acabou: a partida comeca ali mesmo, sem esperar
            tocador.aoTerminar.AddListener(() => { if (modo == Modo.Cena) { modo = Modo.Fim; fimEm = Time.time + 0.05f; } });

            // ---- cena unica: o mundo vai para a escala e a posicao da partida, uma vez so ----
            config = Resources.Load<TuningConfig>("TuningConfig");
            raio = config != null ? config.circleRadius : 5f;
            mundo = tocador.transform;
            Mundo.Aplicar(mundo, raio);
            e = mundo.lossyScale.x;
            tocador.nevoaInicio *= e; tocador.nevoaFim *= e;
            foreach (Light luz in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (luz.type == LightType.Directional) luz.transform.rotation = mundo.rotation * luz.transform.rotation;
            Mundo.Clareira(mundo, Mundo.CameraDoJogo(raio), raio);
            AppEntry.Roteador = Roteia;

            texLisa = Resources.Load<Texture2D>("Abertura/tampa-lisa");
            texTampa[0] = Resources.Load<Texture2D>("Abertura/tampa-estudio");
            texTampa[1] = Resources.Load<Texture2D>("Abertura/tampa-estudio-en");
            // Frente do caixote: quem nunca jogou ve o TUTORIAL logo abaixo do JOGAR; depois ele desce para o lado do PERSONAGEM.
            CarregaFrente();
            texOpcoes[1] = Resources.Load<Texture2D>("Abertura/menu-opcoes-en");
            texLateral[1] = Resources.Load<Texture2D>("Abertura/menu-lateral-en");
            texCreditos[0] = Resources.Load<Texture2D>("Abertura/creditos-chao");
            texCreditos[1] = Resources.Load<Texture2D>("Abertura/creditos-chao-en");
            texEstudio = texTampa[0];

            // O carimbo nasce aqui, antes do Start do visual retro, para ganhar o mesmo material das outras pecas.
            var modelo = Resources.Load<GameObject>("Abertura/carimbo");
            carimbo = new GameObject("Carimbo").transform;
            if (modelo != null)
            {
                var copia = Instantiate(modelo, carimbo);
                var rs = copia.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    copia.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z); // base no chao, centrado
                }
            }
            carimbo.gameObject.SetActive(false);

            MontarCreditos();
            MontarTela();
            if (FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>();
            if (FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            CamJ c = Cam(EntrarNoTitulo ? "titulo" : jaCarimbou ? "menu" : "espera");
            camPos = V(c.p); camOlhar = V(c.o); camFov = c.f;
            if (EntrarNoTitulo) { modo = modoAnt = Modo.Titulo; relogio = 8f; jaCarimbou = true; EntrarNoTitulo = false; }
            else if (jaCarimbou) { modo = modoAnt = Modo.Menu; relogio = 8f; }
            MusicaRetro.Tocar(MusicaRetro.Clima.Menu);
            MusicaRetro.Abafar(false);
            MusicaRetro.Volume(1f, 2.5f); // quem chega de uma partida ouve a musica abrir aos poucos
        }

        IEnumerator Start()
        {
            yield return null; // um quadro: o visual retro ja trocou os materiais
            foreach (var r in tocador.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    if (m.name.StartsWith("TampaEstudio")) matTampa = m;
                    else if (m.name.StartsWith("MenuFrente"))
                    {
                        matFrente = m; if (texFrente[0] == null) texFrente[0] = LeTextura(m);
                        var mf = r.GetComponent<MeshFilter>();
                        float meia = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.extents.z : 0.17f;
                        // texto de pe na frente do caixote: quem olha de frente ve a direita do texto no -X da peca
                        if (paginaFrente == null) paginaFrente = PaginaOpcoes.Criar(r.transform, new Vector3(0f, 0f, meia + 0.03f), Quaternion.LookRotation(Vector3.back, Vector3.up), 1000f, 620f);
                    }
                    else if (m.name.StartsWith("MenuOpcoes")) { matOpcoes = m; texOpcoes[0] = LeTextura(m); }
                    else if (m.name.StartsWith("MenuLateral")) { matLateral = m; texLateral[0] = LeTextura(m); }
                    else if (m.name.StartsWith("TampaPagina"))
                    {
                        matPagina = m;
                        var mf = r.GetComponent<MeshFilter>();
                        float meia = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.extents.y : 0.17f;
                        if (pagina == null) pagina = PaginaOpcoes.Criar(r.transform, meia);
                    }
                }
            }
            foreach (Transform t in tocador.transform)
                if (t.name.StartsWith("CaixoteEsquerda")) caixote = t;
            MontarSeta();
            // a tampa de tras comeca lisa: o tutorial pintado nela nao vale mais (o botao abre o tutorial de verdade)
            PoeTextura(matPagina, texLisa);
            Loc.OnLanguageChanged += AplicaIdioma;
            AplicaIdioma();
            pronto = true;
        }

        void OnDestroy()
        {
            Loc.OnLanguageChanged -= AplicaIdioma;
            if (AppEntry.Roteador == Roteia) AppEntry.Roteador = null;
        }

        static string T(string pt, string en) { return Loc.Current == Language.Portuguese ? pt : en; }

        static Texture LeTextura(Material m)
        {
            if (m.HasProperty("_BaseMap")) return m.GetTexture("_BaseMap");
            return m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : null;
        }

        // Frente do caixote nas duas arrumacoes: "primeira" (nunca jogou) e "normal". Chamado de novo quando o teste troca.
        void CarregaFrente()
        {
            string arrumacao = GameSettings.Played ? "normal" : "primeira";
            var frente = Resources.Load<TextAsset>("Abertura/menu-frente");
            if (frente != null)
            {
                var f = JsonUtility.FromJson<FrenteJ>(frente.text);
                d.menu = GameSettings.Played ? f.normal : f.primeira;
            }
            texFrente[0] = Resources.Load<Texture2D>("Abertura/menu-frente-" + arrumacao + "-pt");
            texFrente[1] = Resources.Load<Texture2D>("Abertura/menu-frente-" + arrumacao + "-en");
            if (d.menu != null && sel >= d.menu.Length) sel = 0;
        }

        // Troca a tinta dos caixotes, da tampa e dos creditos pela do idioma escolhido em Opcoes > Idioma.
        void AplicaIdioma()
        {
            int i = Loc.Current == Language.Portuguese ? 0 : 1;
            PoeTextura(matFrente, texFrente[i] != null ? texFrente[i] : texFrente[0]);
            PoeTextura(matOpcoes, texOpcoes[i] != null ? texOpcoes[i] : texOpcoes[0]);
            PoeTextura(matLateral, texLateral[i] != null ? texLateral[i] : texLateral[0]);
            texEstudio = texTampa[i] != null ? texTampa[i] : texTampa[0];
            if (matCreditos != null) matCreditos.mainTexture = texCreditos[i] != null ? texCreditos[i] : texCreditos[0];
            if (letreiro != null) letreiro.text = T("A partida começa!", "The match begins!");
        }

        CamJ Cam(string nome)
        {
            foreach (var c in d.cams) if (c.nome == nome) return c;
            return d.cams[0];
        }

        static void PoeTextura(Material m, Texture t)
        {
            if (m == null || t == null) return;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            else if (m.HasProperty("baseColorTexture")) m.SetTexture("baseColorTexture", t);
        }

        static Material Tinta(Color cor)
        {
            var m = new Material(Shader.Find("BananaRoulette/Retro"));
            m.SetColor("_BaseColor", cor); m.SetFloat("_SemLuz", 1f); m.SetFloat("_Cull", 0f);
            return m;
        }

        // Seta que marca a opcao escolhida, colada na face do caixote.
        void MontarSeta()
        {
            if (caixote == null) return;
            seta = new GameObject("Seta do menu").transform;
            seta.SetParent(caixote, false);
            var malha = new UnityEngine.Mesh();
            // ponta virada para -X (na Unity o X do three.js e espelhado: -X e a direita de quem olha a frente)
            malha.vertices = new[] { new Vector3(0.28f, 0.3f, 0f), new Vector3(-0.3f, 0f, 0f), new Vector3(0.28f, -0.3f, 0f) };
            malha.triangles = new[] { 0, 1, 2 };
            malha.RecalculateBounds();
            Camada("contorno", malha, Tinta(new Color(0.118f, 0.059f, 0.047f)), 1.35f, 0f);
            Camada("miolo", malha, Tinta(new Color(0.957f, 0.761f, 0.122f)), 1f, 0.02f);
            seta.gameObject.SetActive(false);
        }

        void Camada(string nome, UnityEngine.Mesh malha, Material m, float escala, float z)
        {
            var go = new GameObject(nome, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(seta, false);
            go.transform.localScale = Vector3.one * escala;
            go.transform.localPosition = new Vector3(0f, 0f, z);
            go.GetComponent<MeshFilter>().sharedMesh = malha;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Creditos riscados no chao: um plano deitado, que aparece e some.
        void MontarCreditos()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Creditos no chao";
            Destroy(go.GetComponent<Collider>());
            float[] c = d.creditos;
            go.transform.position = V(c[0], c[1], c[2]);
            go.transform.rotation = mundo.rotation * Quaternion.Euler(90f, 180f, 0f);
            go.transform.localScale = new Vector3(c[3], c[4], 1f) * e;
            matCreditos = new Material(Shader.Find("Sprites/Default"));
            matCreditos.mainTexture = Resources.Load<Texture2D>("Abertura/creditos-chao");
            matCreditos.color = new Color(1f, 1f, 1f, 0f);
            creditos = go.GetComponent<Renderer>();
            creditos.sharedMaterial = matCreditos;
            creditos.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            creditos.enabled = false;
        }

        // Dica no pe da tela e o letreiro do fim da abertura.
        void MontarTela()
        {
            var go = new GameObject("Tela do menu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            tela = go.GetComponent<Canvas>();
            tela.renderMode = RenderMode.ScreenSpaceOverlay;
            tela.sortingOrder = 10;
            var escala = go.GetComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escala.referenceResolution = new Vector2(1920f, 1080f);
            escala.matchWidthOrHeight = 0.5f;

            dica = UiFactory.CreateText(go.transform, "Dica", "", 34, TextAnchor.MiddleCenter, Color.white);
            Sombra(dica);
            var rt = dica.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 58f); rt.sizeDelta = new Vector2(0f, 120f);
            dica.alignment = TextAnchor.LowerCenter; dica.supportRichText = true; // cabe a linha do teste por cima da dica

            letreiro = UiFactory.CreateText(go.transform, "Letreiro", "A partida começa!", 120, TextAnchor.MiddleCenter, new Color(1f, 0.84f, 0.2f));
            letreiro.fontStyle = FontStyle.Bold;
            Sombra(letreiro);
            rt = letreiro.rectTransform;
            rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 120f); rt.sizeDelta = new Vector2(0f, 200f);
            letreiro.enabled = false;
        }

        static void Sombra(Text t)
        {
            var s = t.gameObject.AddComponent<Outline>();
            s.effectColor = new Color(0.1f, 0.05f, 0.03f, 0.95f);
            s.effectDistance = new Vector2(3f, -3f);
        }

        // ------------------------------------------------------------------ atalhos de teste

        /// <summary>Em que tela o menu esta agora (Espera, Carimbo, Titulo, Menu, Opcoes, Pagina, Creditos, Cena, Fim).</summary>
        public string ModoAtual { get { return modo.ToString(); } }

        /// <summary>Pula direto para uma tela do menu, sem clicar. Serve para testar.</summary>
        public void IrParaModo(string nome, float noRelogio = -1f)
        {
            modo = (Modo)Enum.Parse(typeof(Modo), nome);
            if (noRelogio >= 0f) relogio = noRelogio;
        }

        /// <summary>Marca a opcao de numero i (comecando do zero) e, se pedido, a aciona como um clique.</summary>
        public void Escolhe(int i, bool aciona)
        {
            if (modo == Modo.Opcoes) { selO = Mathf.Clamp(i, 0, d.opcoes.Length - 1); if (aciona) { if (d.opcoes[selO].nome == "voltar") modo = Modo.Menu; else AbrePagina(d.opcoes[selO].nome); } }
            else { sel = Mathf.Clamp(i, 0, d.menu.Length - 1); if (aciona) Ativa(d.menu[sel].nome); }
        }

        /// <summary>A pagina de opcoes aberta na tampa (nula antes de o menu ficar pronto). Serve para testar.</summary>
        public PaginaOpcoes Pagina { get { return modo == Modo.Personagem ? paginaFrente : pagina; } }

        // ------------------------------------------------------------------ entrada

        void Update()
        {
            if (!pronto || emPartida) return;
            float dt = Time.deltaTime;
            Entrada();
            Passo(dt);
            Desenha(dt);
        }

        void Entrada()
        {
            var tec = Keyboard.current; var rato = Mouse.current;
            bool clique = rato != null && rato.leftButton.wasPressedThisFrame;
            bool enter = tec != null && (tec.enterKey.wasPressedThisFrame || tec.numpadEnterKey.wasPressedThisFrame || tec.spaceKey.wasPressedThisFrame);
            bool esc = tec != null && tec.escapeKey.wasPressedThisFrame;
            bool qualquer = clique || (tec != null && tec.anyKey.wasPressedThisFrame);
            int passo = 0;
            if (tec != null)
            {
                if (tec.downArrowKey.wasPressedThisFrame || tec.sKey.wasPressedThisFrame || tec.rightArrowKey.wasPressedThisFrame) passo = 1;
                if (tec.upArrowKey.wasPressedThisFrame || tec.wKey.wasPressedThisFrame || tec.leftArrowKey.wasPressedThisFrame) passo = -1;
            }

            switch (modo)
            {
                case Modo.Espera:
                    if (qualquer) { relogio = 0f; modo = Modo.Carimbo; }
                    break;
                case Modo.Carimbo:
                    if (qualquer && relogio > 1.2f) { relogio = Mathf.Max(relogio, 5f); modo = Modo.Titulo; }
                    break;
                case Modo.Titulo:
                    if (qualquer) modo = Modo.Menu;
                    break;
                case Modo.Menu:
                {
                    int em = OpcaoSobOPonteiro(d.menu, true);
                    if (em >= 0 && rato != null && (rato.delta.ReadValue().sqrMagnitude > 0f || clique)) sel = em;
                    if (passo != 0) { sel = (sel + passo + d.menu.Length) % d.menu.Length; SomRetro.Tom(520f, 0.04f, "square", 0.04f); }
                    // F3 = botao de teste: troca entre "primeira vez" (historia inteira) e "ja jogou" (entrada curta)
                    if (tec != null && tec.f3Key.wasPressedThisFrame)
                    {
                        GameSettings.SetPlayed(!GameSettings.Played);
                        CarregaFrente(); AplicaIdioma();
                        SomRetro.Tom(GameSettings.Played ? 520f : 780f, 0.1f, "square", 0.06f);
                        break;
                    }
                    if ((clique && em >= 0) || enter) Ativa(d.menu[sel].nome);
                    break;
                }
                case Modo.Opcoes:
                {
                    int em = OpcaoSobOPonteiro(d.opcoes, false);
                    if (em >= 0 && rato != null && (rato.delta.ReadValue().sqrMagnitude > 0f || clique)) selO = em;
                    if (passo != 0) { selO = (selO + passo + d.opcoes.Length) % d.opcoes.Length; SomRetro.Tom(520f, 0.04f, "square", 0.04f); }
                    if (esc) { modo = Modo.Menu; break; }
                    if ((clique && em >= 0) || enter)
                    {
                        string nome = d.opcoes[selO].nome;
                        if (nome == "voltar") modo = Modo.Menu;
                        else AbrePagina(nome);
                    }
                    break;
                }
                case Modo.Pagina:
                    if (pagina == null) { if (qualquer) modo = origem; }
                    else if (pagina.Entrada(cam)) { pagina.Fechar(); modo = origem; if (!perguntando) { CarregaFrente(); AplicaIdioma(); } }
                    break;
                case Modo.Personagem:
                    if (paginaFrente == null || paginaFrente.Entrada(cam)) FechaPersonagem();
                    break;
                case Modo.Creditos:
                    if (qualquer) modo = Modo.Menu;
                    break;
                case Modo.Cena:
                    if (enter || esc) ComecaPartida();
                    break;
            }
        }

        void Ativa(string nome)
        {
            if (nome == "jogar")
            {
                // Primeira vez: antes de jogar, pergunta se quer o tutorial (na tampa do caixote de tras).
                if (!GameSettings.Played && pagina != null)
                {
                    SomRetro.Tom(300f, 0.08f, "square", 0.05f);
                    PoeTextura(matPagina, texLisa);
                    pagina.AoEscolher = resposta =>
                    {
                        GameSettings.SetPlayed(true);
                        pagina.Fechar();
                        // primeira vez: a historia aparece nos dois casos; o tutorial vem depois dela
                        aposHistoria = resposta == "tutorial" ? AppEntry.Screen.Tutorial : AppEntry.Screen.Game;
                        ComecaAbertura();
                    };
                    pagina.Abrir("primeira");
                    perguntando = true;
                    origem = Modo.Menu; modo = Modo.Pagina;
                }
                else if (GameSettings.Played)
                {
                    // Ja jogou: nada de historia. A camera so se afasta e o macaco do fundo joga a bomba para a roda.
                    SomRetro.Ruido(0.5f, 0.2f, 500f, "bandpass");
                    GameManager.EntradaCurta = true;
                    IrPara(AppEntry.Screen.Game);
                }
                else ComecaAbertura();
            }
            else if (nome == "personagem") AbrePersonagem();
            else if (nome == "tutorial")
            {
                SomRetro.Tom(300f, 0.08f, "square", 0.05f);
                bool primeira = !GameSettings.Played;
                GameSettings.SetPlayed(true);
                if (primeira) { aposHistoria = AppEntry.Screen.Tutorial; ComecaAbertura(); } // nunca jogou: ve a historia e depois o tutorial
                else IrPara(AppEntry.Screen.Tutorial);
            }
            else if (nome == "opcoes") { SomRetro.Tom(300f, 0.08f, "square", 0.05f); modo = Modo.Opcoes; }
            else if (nome == "creditos") { SomRetro.Tom(300f, 0.08f, "square", 0.05f); modo = Modo.Creditos; }
        }

        // A camera sai de onde esta direto para dentro da cena: a abertura comeca do ponto em que ela se afasta.
        void ComecaAbertura()
        {
            SomRetro.Ruido(0.5f, 0.2f, 500f, "bandpass");
            jaCarimbou = true;
            PoeTextura(matTampa, texEstudio);
            // o macaco que recebe a bomba no fim da abertura e o jogador: ja aparece com a cor de pelo escolhida
            foreach (Transform t in mundo)
            {
                if (!t.name.StartsWith("MacacoRoda1")) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials)
                        if (m != null && m.name.StartsWith("Pelo") && !m.name.StartsWith("PeloClaro") && m.HasProperty("_BaseColor"))
                            m.SetColor("_BaseColor", Aparencia.Pelo(GameSettings.Fur).cor);
            }
            tocador.MisturarDe(cam.transform.position, cam.transform.rotation, cam.fieldOfView);
            tocador.controlaCamera = true;
            tocador.TocarDe(0.3f);
            modo = Modo.Cena;
        }

        // ------------------------------------------------------------------ personagem

        // Onde o macaco de mostra fica (ao lado do caixote de tras) e de onde a camera olha os dois.
        static readonly Vector3 LugarDoMacaco = new Vector3(-1.2f, 0f, 6.6f);
        const float EscalaDaMostra = 0.55f;
        PaginaOpcoes paginaFrente; // as escolhas ficam escritas na frente do caixote do menu, de pe, ao lado do macaco
        static readonly Vector3 CamPersonagemP = new Vector3(5.5f, 5.4f, 25f), CamPersonagemO = new Vector3(6.2f, 4.4f, 1f);
        const float CamPersonagemF = 34f;

        MacacoVisual mostra;
        bool perguntando; // a pagina aberta e o aviso de primeira vez, nao uma pagina de opcoes
        GameObject bombaMostra;

        /// <summary>Aciona uma opcao do menu pelo nome ("jogar", "tutorial", "personagem"...). Usado pela gravacao.</summary>
        public void Ativar(string nome) { Ativa(nome); }

        void AbrePersonagem()
        {
            if (paginaFrente == null) return;
            SomRetro.Tom(300f, 0.08f, "square", 0.05f);
            PoeTextura(matFrente, texLisa); // a frente do caixote fica lisa enquanto as escolhas estao escritas nela
            if (mostra == null)
            {
                var lugar = new GameObject("Macaco de mostra");
                lugar.transform.position = W(LugarDoMacaco);
                Vector3 paraACamera = W(CamPersonagemP) - W(LugarDoMacaco); paraACamera.y = 0f;
                lugar.transform.rotation = Quaternion.LookRotation(paraACamera);
                mostra = MacacoVisual.Criar(lugar.transform, Vector3.zero, EscalaDaMostra * e, Aparencia.Pelo(GameSettings.Fur).cor);
                bombaMostra = new GameObject("Bomba de mostra");
                pavioDaMostra = BananaCarrier.Montar3D(bombaMostra, EscalaDaMostra * e * 1.4f, GameSettings.Bomb); // 1,4: o tamanho para o qual as maos foram posadas
            }
            if (mostra != null) { mostra.transform.parent.gameObject.SetActive(true); mostra.Laco("segura1"); }
            if (bombaMostra != null) bombaMostra.SetActive(true);
            faseMostra = 0; queimaMostra = 0f; tMostra = 0f;
            if (pavioDaMostra != null && mostra != null) { pavioDaMostra.SeguirPonto(mostra.PontoMaco); pavioDaMostra.UpdateFuseVisual(0f); }
            VesteMostra();
            paginaFrente.AoMudar = VesteMostra;
            paginaFrente.Abrir("personagem");
            modo = Modo.Personagem;
        }

        // O macaco de mostra fica calmo, para dar para ver o rosto e os acessorios: so faz o malabarismo leve com a
        // bomba. O nervoso aparece no suor, que aumenta com o pavio. Quando falta pouco ele joga a bomba para o lado,
        // ela estoura no chao (clarao, tremor da tela), ele se encolhe e cobre a cabeca; depois outra cai na mao.
        BananaCarrier pavioDaMostra;
        int faseMostra;            // 0 segurando, 1 bomba voando, 2 se protegendo, 3 nova caindo
        float queimaMostra, tMostra, proxEstalo, tremorMostra;
        Vector3 jogouDe;
        static readonly Vector3 OndeEstoura = new Vector3(-7.4f, 0.5f, 5.2f); // ao lado dele, do lado que a camera mostra

        void CicloDaMostra(float dt)
        {
            if (mostra == null || pavioDaMostra == null || mostra.PontoMaco == null) return;
            tMostra += dt;

            if (faseMostra == 0)
            {
                queimaMostra += dt / 11f;
                pavioDaMostra.UpdateFuseVisual(queimaMostra);
                mostra.Laco("segura1");
                mostra.Suor = queimaMostra;

                if (Time.time >= proxEstalo)
                {
                    proxEstalo = Time.time + Mathf.Lerp(0.5f, 0.12f, queimaMostra);
                    SomRetro.Ruido(0.05f, 0.03f, 6000f, "highpass");
                }

                if (queimaMostra >= 0.9f)
                {
                    faseMostra = 1; tMostra = 0f;
                    mostra.Tocar(mostra.transform.InverseTransformPoint(W(OndeEstoura)).x < 0f ? "jogaE" : "jogaD");
                    SomRetro.Ruido(0.4f, 0.14f, 800f, "bandpass", 0.15f);
                }
            }
            else if (faseMostra == 1)
            {
                // a bomba fica na mao durante o recolhimento do braco e so entao sai, em arco, para o lado
                const float solta = 0.16f, voo = 0.7f;
                if (tMostra < solta) { jogouDe = mostra.PontoMaco.position; return; }
                pavioDaMostra.SeguirPonto(null);
                mostra.Suor = 0f;
                float k = Mathf.Clamp01((tMostra - solta) / voo);
                Vector3 p = Vector3.Lerp(jogouDe, W(OndeEstoura), k);
                p.y += Mathf.Sin(k * Mathf.PI) * 4.5f * e;
                bombaMostra.transform.position = p;
                bombaMostra.transform.Rotate(Vector3.forward, 700f * dt, Space.Self);
                if (k >= 1f)
                {
                    Explosao.Criar(W(OndeEstoura), 0.7f);
                    SomRetro.Ruido(0.7f, 0.55f, 180f, "lowpass");
                    SomRetro.Tom(90f, 0.5f, "sine", 0.45f, 35f);
                    tremorMostra = 1f;
                    bombaMostra.SetActive(false);
                    mostra.Tocar("protege");
                    mostra.Laco("parado");
                    faseMostra = 2; tMostra = 0f;
                }
            }
            else if (faseMostra == 2)
            {
                if (tMostra > 1.5f)
                {
                    // outra bomba vem do alto
                    faseMostra = 3; tMostra = 0f; queimaMostra = 0f;
                    bombaMostra.SetActive(true);
                    pavioDaMostra.UpdateFuseVisual(0f);
                    mostra.Tocar("recebe");
                    SomRetro.Tom(1500f, 0.45f, "sine", 0.05f, 350f);
                }
            }
            else
            {
                float k = Mathf.Clamp01(tMostra / 0.45f);
                bombaMostra.transform.position = mostra.PontoMaco.position + Vector3.up * (16f * e * (1f - k * k));
                bombaMostra.transform.Rotate(Vector3.forward, 500f * dt, Space.Self);
                if (k >= 1f)
                {
                    SomRetro.Tom(220f, 0.1f, "sine", 0.12f, 140f); // o peso caindo na mao
                    pavioDaMostra.SeguirPonto(mostra.PontoMaco);
                    mostra.Laco("segura1");
                    faseMostra = 0; tMostra = 0f;
                }
            }
        }

        void VesteMostra()
        {
            Aparencia.VestirJogador(mostra);
            Aparencia.PintaBomba(bombaMostra, GameSettings.Bomb);
        }

        void FechaPersonagem()
        {
            paginaFrente.AoMudar = null;
            paginaFrente.Fechar();
            AplicaIdioma(); // devolve a pintura do menu a frente do caixote
            if (mostra != null) { mostra.Suor = 0f; mostra.transform.parent.gameObject.SetActive(false); }
            if (bombaMostra != null) bombaMostra.SetActive(false);
            modo = Modo.Menu;
        }

        void AbrePagina(string nome)
        {
            // a tampa fica lisa e a pagina e escrita por cima, ligada aos ajustes de verdade
            perguntando = false;
            if (pagina != null) { PoeTextura(matPagina, texLisa); pagina.Abrir(nome); }
            else PoeTextura(matPagina, Resources.Load<Texture2D>("Abertura/pagina-" + nome));
            origem = Modo.Opcoes; modo = Modo.Pagina;
            SomRetro.Tom(300f, 0.08f, "square", 0.05f);
        }

        AppEntry.Screen aposHistoria = AppEntry.Screen.Game; // para onde a historia leva quando acaba: partida ou tutorial
        void ComecaPartida() { jaCarimbou = true; var destino = aposHistoria; aposHistoria = AppEntry.Screen.Game; IrPara(destino); }

        // ------------------------------------------------------------------ final da historia (o jogador venceu)

        // O que o final mexe na tela e precisa ser devolvido quando a partida acabar.
        bool finalAtivo; Color fundoAntes; CameraClearFlags limpaAntes; bool nevoaAntes;
        readonly System.Collections.Generic.List<Canvas> telasDoFinal = new System.Collections.Generic.List<Canvas>();
        readonly System.Collections.Generic.List<GameObject> presosDoFinal = new System.Collections.Generic.List<GameObject>();
        static readonly Color CeuDoFinal = new Color32(0x8E, 0xC5, 0xE8, 0xFF);

        /// <summary>Em que ponto a cena final esta (serve para conferir por foto).</summary>
        public static string EtapaDoFinal = "";

        /// <summary>Sobe a cada partida montada. Serve para uma cena comprida saber se a partida dela ainda existe.</summary>
        public int Partida { get; private set; }
        int partidaDoFinal;
        bool FinalCaducou { get { return partidaDoFinal != Partida; } }

        // ---- a floresta atras do macaco, na vitoria ----
        // Atras do lugar do jogador quase nao ha floresta: a abertura nunca olha para la, e a clareira da partida
        // (Mundo.Clareira) apaga tronco, copa e pedra entre a camera da partida e a roda. Na vitoria a camera olha
        // justamente para la, e o macaco ficava sozinho num gramado. Entao, so durante o final:
        //   1. volta a mostrar o que a clareira apagou ATRAS dele (o que fica entre ele e a camera continua apagado);
        //   2. poe atras dele uma copia da floresta que fica atras dos caixotes, com meia volta em torno do centro da
        //      roda: e a mesma floresta que o jogador viu a partida inteira.
        // DesfazFinal tira as duas coisas.
        readonly System.Collections.Generic.List<Renderer> religadosDoFinal = new System.Collections.Generic.List<Renderer>();
        GameObject fundoDoFinal;

        void MontaFundoDoFinal(MonkeySlot eu)
        {
            TiraFundoDoFinal();
            Transform cenario = null;
            foreach (Transform t in mundo) if (t.name.StartsWith("Cenario")) cenario = t;
            if (cenario == null || eu == null) return;
            Vector3 lugar = eu.transform.position, atras = -eu.transform.forward;
            atras.y = 0f; atras.Normalize();

            // 1. o que a clareira apagou atras dele
            foreach (Renderer r in cenario.GetComponentsInChildren<Renderer>(false))
            {
                if (r.enabled) continue;
                Vector3 c = r.bounds.center - lugar; c.y = 0f;
                if (Vector3.Dot(c, atras) < 1.5f) continue;
                r.enabled = true; religadosDoFinal.Add(r);
            }

            // 2. a floresta de tras dos caixotes, girada para tras dele (o centro da roda e a origem: ver Mundo)
            var copiar = new System.Collections.Generic.List<Transform>();
            float perto = raio + 7f, longe = raio + 40f; // de perto ficam os caixotes de bombas: esses nao
            foreach (Transform peca in cenario)
            {
                if (!peca.gameObject.activeInHierarchy) continue;
                Renderer[] rs = peca.GetComponentsInChildren<Renderer>(false);
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                if (b.size.y < 0.3f) continue; // chao e capim: atras dele ja tem, e chao em dobro pisca
                Vector3 p = b.center; p.y = 0f;
                float d = p.magnitude;
                if (d < perto || d > longe || Vector3.Angle(p, -atras) > 55f) continue;
                copiar.Add(peca);
            }
            fundoDoFinal = new GameObject("Fundo do final");
            fundoDoFinal.transform.SetParent(cenario, false); // mesmo pai: a copia sai na mesma escala
            Quaternion meiaVolta = Quaternion.Euler(0f, 180f, 0f);
            foreach (Transform peca in copiar)
            {
                Transform c = Instantiate(peca.gameObject, fundoDoFinal.transform).transform;
                c.SetPositionAndRotation(meiaVolta * peca.position, meiaVolta * peca.rotation);
            }
        }

        void TiraFundoDoFinal()
        {
            foreach (Renderer r in religadosDoFinal) if (r != null) r.enabled = false;
            religadosDoFinal.Clear();
            if (fundoDoFinal != null) { fundoDoFinal.SetActive(false); Destroy(fundoDoFinal); fundoDoFinal = null; }
        }

        /// <summary>
        /// Devolve o que o final da historia mudou: o fundo e a nevoa da camera e, com tudo = true, as telas e as pecas
        /// presas na camera que ele escondeu. A tela de vitoria chama sem "tudo" antes de a camera viajar ate a logo
        /// (para a floresta aparecer certa no caminho); o fim da partida chama com tudo.
        /// </summary>
        public void DesfazFinal(bool tudo = true)
        {
            TiraFundoDoFinal();
            if (finalAtivo)
            {
                finalAtivo = false;
                cam.clearFlags = limpaAntes; cam.backgroundColor = fundoAntes; RenderSettings.fog = nevoaAntes;
            }
            if (!tudo) return;
            foreach (Canvas c in telasDoFinal) if (c != null) c.enabled = true;
            foreach (GameObject g in presosDoFinal) if (g != null) g.SetActive(true);
            telasDoFinal.Clear(); presosDoFinal.Clear();
        }

        void CeuLimpo() { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = CeuDoFinal; RenderSettings.fog = false; }

        /// <summary>
        /// O fim da historia, para quem vence a partida. Termina com a camera no macaco do jogador, que fica comendo
        /// banana em laco: e por cima disso que a tela "VOCE GANHOU" aparece (TelaDeFim). Enter ou Esc pulam para la.
        ///   1. acabaram as bombas: o macaco do fundo pega a ultima, acesa, e joga para o alto;
        ///   2. o aviador que jogou a bituca esta rindo, debochado; a bomba cai no colo dele; ele para de rir, olha para
        ///      baixo, a camera mostra o pavio no fim, e ele encara a camera, serio (o aviao nao aparece explodindo);
        ///   3. o macaco do jogador, sorrindo o tempo todo: olha para o alto, o clarao acende o rosto, ele gargalha,
        ///      pega uma banana, descasca e morde.
        /// </summary>
        public IEnumerator FinalDaVitoria(MacacoVisual lancador, MonkeySlot eu, BananaCarrier bomba)
        {
            bool pulou = false;
            partidaDoFinal = Partida;
            Func<bool> pula = () =>
            {
                if (FinalCaducou) pulou = true; // a partida foi desmontada no meio da cena
                var k = Keyboard.current;
                if (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame)) pulou = true;
                return pulou;
            };
            MusicaRetro.Tocar(MusicaRetro.Clima.Vilao);
            MusicaRetro.Perigo = 0f;
            PausaNoCaixote.Travada = true; // na vitoria o Esc nao abre o menu da partida

            // tela limpa: some todo o HUD e o que estiver preso na camera. O quadro do efeito de pixel (filho do
            // VisualRetro, "Quadro (pixel)") fica: e nele que a imagem do jogo aparece. Antes ele sumia junto, e no
            // executavel, onde o pixel vem ligado, a cena de vitoria inteira ficava preta (01/12/2026).
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.enabled && !c.name.StartsWith("Tela") && c.GetComponentInParent<VisualRetro>() == null) { c.enabled = false; telasDoFinal.Add(c); }
            foreach (Transform filho in cam.transform)
                if (filho.gameObject.activeSelf) { filho.gameObject.SetActive(false); presosDoFinal.Add(filho.gameObject); }
            if (!finalAtivo) { finalAtivo = true; fundoAntes = cam.backgroundColor; limpaAntes = cam.clearFlags; nevoaAntes = RenderSettings.fog; }
            EtapaDoFinal = "comeco";

            // ---- 1. a ultima bomba vai para o alto ----
            if (lancador != null && lancador.PontoMaco != null && bomba != null)
            {
                foreach (Transform irma in lancador.transform.parent)
                    if (irma.name.StartsWith("Bomba acesa")) irma.gameObject.SetActive(false); // acabaram: so sobrou a da mao
                bomba.gameObject.SetActive(true);
                bomba.UpdateFuseVisual(0.8f);
                bomba.SeguirPonto(lancador.PontoMaco);
                Transform corpo = lancador.transform;
                Vector3 paraARoda = -corpo.position; paraARoda.y = 0f;
                if (paraARoda.sqrMagnitude > 0.01f) corpo.rotation = Quaternion.LookRotation(paraARoda);
                lancador.Laco("segura1");
                Vector3 rosto = corpo.position + Vector3.up * 2.3f;
                Vector3 pc = corpo.position + corpo.forward * 6.5f + corpo.right * 1.6f + Vector3.up * 2.8f;
                for (float t = 0f; t < 1.5f && !pula(); t += Time.deltaTime)
                {
                    if (t > 1.0f) EtapaDoFinal = "ultima";
                    cam.transform.position = pc; cam.transform.LookAt(rosto); cam.fieldOfView = Mathf.Lerp(40f, 34f, t / 1.5f);
                    yield return null;
                }
                if (!pulou)
                {
                    lancador.Tocar("jogaCima");
                    SomRetro.Grito(820f, 520f, 0.25f, 0.4f);
                    for (float t = 0f; t < 0.3f; t += Time.deltaTime) yield return null;
                    bomba.SeguirPonto(null);
                    lancador.Laco("olhando");
                    SomRetro.Tom(600f, 0.9f, "sine", 0.07f, 1900f); // assobio subindo
                    Vector3 de = bomba.transform.position;
                    for (float t = 0f; t < 1f && !pula(); t += Time.deltaTime / 1.0f)
                    {
                        if (t > 0.45f) EtapaDoFinal = "sobe";
                        Vector3 q = de + Vector3.up * (t * t * 34f + t * 6f);
                        bomba.transform.position = q;
                        bomba.transform.Rotate(Vector3.forward, 700f * Time.deltaTime, Space.Self);
                        cam.transform.position = pc;
                        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(Vector3.Lerp(rosto, q, 0.75f) - pc), Time.deltaTime * 6f);
                        yield return null;
                    }
                }
                bomba.gameObject.SetActive(false);
            }

            // ---- 2. o aviador ----
            if (!pulou) yield return CenaDoAviador(pula);
            if (FinalCaducou) yield break;

            // ---- 3. o jogador (termina com ele comendo banana em laco, e a camera fica nele) ----
            yield return CenaDoJogador(eu, pula);
            if (FinalCaducou) yield break;
            EtapaDoFinal = "fim";
        }

        // Plano 2. Um modelo so do aviador (Resources/Jogo/aviador-final.glb), com animacao propria de 7,6 s feita na
        // previa (poseAviadorFinal). Os instantes abaixo sao os de la: ri ate 2,2 s, quando a bomba cai no colo; olha
        // para baixo; de 3,4 a 5,0 s a camera mostra o pavio de perto; de 5,0 em diante ele vira e encara a camera.
        // No modelo o X vem espelhado: um ponto (x, y, z) da previa fica em (-x, y, z) aqui.
        IEnumerator CenaDoAviador(Func<bool> pula)
        {
            Transform velho = null;
            foreach (Transform t in mundo) if (t.name.StartsWith("Aviador")) velho = t;
            var modelo = Resources.Load<GameObject>("Jogo/aviador-final");
            AnimationClip[] clipes = Resources.LoadAll<AnimationClip>("Jogo/aviador-final");
            if (velho == null || modelo == null || clipes.Length == 0 || !clipes[0].legacy) yield break;

            GameObject inst = Instantiate(modelo, velho.parent);
            inst.name = "Aviador do final";
            inst.transform.localPosition = velho.localPosition; // la no alto, onde ele voa na abertura
            inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
            VisualRetro.Converter(inst);
            foreach (Camera c in inst.GetComponentsInChildren<Camera>(true)) c.enabled = false;
            Transform av = inst.transform;
            foreach (Transform t in inst.transform) if (t.name.StartsWith("Aviador")) av = t;
            Animation anim = inst.GetComponent<Animation>();
            if (anim == null) anim = inst.AddComponent<Animation>();
            anim.playAutomatically = false; anim.Stop();
            if (anim.GetClip("final") == null) anim.AddClip(clipes[0], "final");
            AnimationState est = anim["final"];
            float duracao = clipes[0].length;

            // a bomba que vai cair no colo dele (entre a barriga e o para-brisa)
            var colo = new GameObject("Bomba no colo do aviador");
            colo.transform.SetParent(av, false);
            BananaCarrier pv = BananaCarrier.Montar3D(colo, 0.5f, GameSettings.Bomb);
            Transform faisca = null;
            foreach (Transform t in colo.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Faisca")) faisca = t;

            CeuLimpo();
            const float Cai = 2.2f, Pavio0 = 3.4f, Pavio1 = 5.0f, Fim = 7.6f;
            float proxRiso = 0.1f; bool bateu = false, encarou = false;
            for (float u = 0f; u < Fim && !pula(); u += Time.deltaTime)
            {
                est.enabled = true; est.weight = 1f; est.time = Mathf.Min(u, duracao - 0.02f);
                anim.Sample();
                est.enabled = false;

                // a bomba chega do alto e fica no colo, o pavio acabando
                float cai = Mathf.Clamp01((u - (Cai - 0.45f)) / 0.45f);
                if (colo.activeSelf != (u >= Cai - 0.45f)) colo.SetActive(u >= Cai - 0.45f);
                colo.transform.localPosition = new Vector3(0f, Mathf.Lerp(13f, 0.9f, cai * cai), 1.9f);
                // para em pe no colo, encostado nele, com o pavio para cima: e o que aparece acima do para-brisa
                colo.transform.localRotation = Quaternion.Euler(0f, 0f, -110f + (1f - cai) * 420f);
                // o pavio queima devagar ate a camera chegar perto; e nesse plano que ele encurta a olhos vistos
                float queimado = u < Pavio0 ? Mathf.Lerp(0.60f, 0.66f, Mathf.Clamp01((u - Cai) / (Pavio0 - Cai)))
                    : u < Pavio1 ? Mathf.Lerp(0.66f, 0.93f, (u - Pavio0) / (Pavio1 - Pavio0))
                    : Mathf.Lerp(0.93f, 0.99f, (u - Pavio1) / (Fim - Pavio1));
                if (pv != null && colo.activeSelf) pv.UpdateFuseVisual(queimado);
                if (!bateu && u >= Cai)
                {
                    bateu = true;
                    SomRetro.Tom(140f, 0.12f, "sine", 0.3f, 80f);
                    SomRetro.Ruido(Fim - Cai, 0.07f, 6000f, "highpass"); // o pavio chiando
                }
                if (u < Cai - 0.05f && u >= proxRiso) { proxRiso += 0.21f; SomRetro.Grito(250f, 190f, 0.09f, 0.28f); } // a risada dele, grave
                if (!encarou && u >= Pavio1 + 0.6f) { encarou = true; SomRetro.Tom(110f, 0.8f, "triangle", 0.12f, 98f); }

                if (u < Pavio0)
                {
                    // de frente e de cima: ele rindo, e o colo aparecendo para a bomba cair a vista
                    Vector3 treme = u >= Cai && u < Cai + 0.2f ? UnityEngine.Random.insideUnitSphere * 0.03f : Vector3.zero;
                    cam.transform.position = av.TransformPoint(new Vector3(-5.5f, 6.5f, 8.5f)) + treme;
                    cam.transform.LookAt(av.TransformPoint(new Vector3(0f, 3.4f, 1.0f)));
                    cam.fieldOfView = Mathf.Lerp(40f, 36f, u / Pavio0);
                    EtapaDoFinal = u > 2.75f ? "avOlha" : u > 1.0f ? "avRi" : EtapaDoFinal;
                }
                else if (u < Pavio1)
                {
                    // o que ele esta olhando: o pavio quase no fim. De lado e de perto, com o ceu atras da faisca
                    // (de cima, na frente do rosto dele, a moldura do para-brisa tampava tudo)
                    Vector3 alvo = faisca != null ? faisca.position : colo.transform.position;
                    cam.transform.position = av.TransformPoint(new Vector3(-2.8f, 3.2f, 1.2f));
                    cam.transform.LookAt(alvo);
                    cam.fieldOfView = Mathf.Lerp(30f, 22f, (u - Pavio0) / (Pavio1 - Pavio0));
                    if (u > Pavio0 + 0.8f) EtapaDoFinal = "avPavio";
                }
                else
                {
                    // do lado para onde ele vira o rosto: encara a camera, serio
                    cam.transform.position = av.TransformPoint(new Vector3(7f, 5.5f, 5.8f));
                    cam.transform.LookAt(av.TransformPoint(new Vector3(0f, 4.9f, 0.3f)));
                    cam.fieldOfView = Mathf.Lerp(32f, 27f, (u - Pavio1) / (Fim - Pavio1));
                    if (u > Pavio1 + 1.3f) EtapaDoFinal = "avEncara";
                }
                yield return null;
            }
            Destroy(inst);
        }

        // Plano 3, e o estado em que a cena acaba: o macaco do jogador, sempre sorrindo. A camera fica parada nele,
        // de baixo para cima, com o ceu de fundo. No fim ele esta no laco "comeBanana" com a banana na mao.
        IEnumerator CenaDoJogador(MonkeySlot eu, Func<bool> pula)
        {
            if (eu == null || eu.Visual == null) yield break;
            MacacoVisual m = eu.Visual;
            eu.EmCena = true; // o lugar na roda para de escolher a animacao dele
            m.Suor = 0f;
            m.Laco("olhaCima");
            yield return null; // um quadro, para a pose valer antes de medir onde esta a cabeca
            if (FinalCaducou) yield break;
            MontaFundoDoFinal(eu);

            CeuLimpo();
            Vector3 cab = eu.Cabeca, frente = eu.transform.forward;
            cam.transform.position = cab + frente * 4.6f + eu.transform.right * 0.9f - Vector3.up * 1.0f;
            cam.transform.LookAt(cab - Vector3.up * 0.45f); // um pouco abaixo do rosto: a mao com a banana cabe no quadro
            cam.fieldOfView = 40f;
            EtapaDoFinal = "olha";

            for (float t = 0f; t < 0.9f && !pula(); t += Time.deltaTime) yield return null;
            if (!pula())
            {
                // a explosao la em cima: so o som, de longe, e a luz na cara dele
                SomRetro.Ruido(1.4f, 0.5f, 140f, "lowpass"); SomRetro.Tom(70f, 0.9f, "sine", 0.4f, 30f);
                StartCoroutine(ClaraoNaCara(eu));
                for (float t = 0f; t < 0.55f && !pula(); t += Time.deltaTime) { if (t > 0.12f) EtapaDoFinal = "clarao"; yield return null; }
            }
            if (!pula())
            {
                m.Laco("gargalha");
                MusicaRetro.Tocar(MusicaRetro.Clima.Alegria);
                for (int i = 0; i < 6; i++) SomRetro.Grito(500f + 25f * (i % 3), 640f + 25f * (i % 3), 0.07f, 0.3f, 0.15f * i);
                for (float t = 0f; t < 1.7f && !pula(); t += Time.deltaTime) { if (t > 0.6f) EtapaDoFinal = "gargalha"; yield return null; }
            }

            // a banana: o laco comeca no ponto em que a mao sobe, vinda de fora do quadro, ja com uma banana inteira
            MusicaRetro.Tocar(MusicaRetro.Clima.Alegria);
            m.LacoDe("comeBanana", 9.5f);
            BananaDeComer.Criar(m);
            // espera ele descascar e dar a primeira mordida; ai a tela "VOCE GANHOU" entra por cima
            for (float t = 0f; t < 6f && !pula(); t += Time.deltaTime)
            {
                float tl = m.TempoDoLaco;
                EtapaDoFinal = tl > 9f || tl < 0.85f ? "pega" : tl < 1.4f ? "descasca" : "morde";
                if (tl > 1.95f && tl < 9f) break;
                yield return null;
            }

            // abre lugar para a tela "VOCE GANHOU": a camera recua um pouco e o macaco vai para a direita do quadro.
            // O titulo e os botoes ficam na coluna da esquerda, e a mao com a casca (que ele joga para a direita)
            // nunca fica atras de um botao.
            Vector3 p0 = cam.transform.position, p1 = cab + frente * 5.6f + eu.transform.right * 0.9f - Vector3.up * 1.0f;
            Vector3 alvo = cab - Vector3.up * 0.55f, dir = alvo - p1, lado = Vector3.Cross(Vector3.up, dir).normalized;
            float largura = 2f * dir.magnitude * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            Quaternion r0 = cam.transform.rotation, r1 = Quaternion.LookRotation(alvo - lado * largura * 0.15f - p1);
            for (float t = 0f; t < 1f && !pula(); t += Time.deltaTime / 0.7f)
            {
                float k = t * t * (3f - 2f * t);
                cam.transform.position = Vector3.Lerp(p0, p1, k); cam.transform.rotation = Quaternion.Slerp(r0, r1, k);
                yield return null;
            }
            cam.transform.position = p1; cam.transform.rotation = r1;
        }

        // A luz da explosao no ceu batendo no rosto: uma luz laranja acima dele e a pele clareando em pulsos.
        IEnumerator ClaraoNaCara(MonkeySlot eu)
        {
            var go = new GameObject("Clarao do ceu", typeof(Light));
            var luz = go.GetComponent<Light>();
            luz.type = LightType.Point; luz.color = new Color(1f, 0.7f, 0.3f); luz.range = 14f;
            go.transform.position = eu.Cabeca + eu.transform.forward * 2.5f + Vector3.up * 3.5f;
            Color ceuDoFinal = cam.backgroundColor;
            float proximo = 0f;
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float k = 1f - t / 1.6f;
                luz.intensity = 60f * k * k * (0.8f + 0.2f * Mathf.Sin(t * 40f));
                cam.backgroundColor = Color.Lerp(ceuDoFinal, new Color(1f, 0.74f, 0.36f), k * k * 0.85f); // o ceu tambem acende
                if (t >= proximo && eu.Visual != null) { proximo = t + 0.16f; if (k > 0.35f) eu.Visual.Piscar(new Color(1f, 0.78f, 0.4f)); }
                yield return null;
            }
            cam.backgroundColor = ceuDoFinal;
            Destroy(go);
        }

        // ------------------------------------------------------------------ cena unica: a partida nasce e some aqui dentro

        TuningConfig config;
        float raio = 5f;
        bool emPartida;
        readonly System.Collections.Generic.HashSet<GameObject> antesDaPartida = new System.Collections.Generic.HashSet<GameObject>();

        // AppEntry.GoTo passa por aqui: nada de carregar cena. Espera um quadro, porque quem pediu a troca
        // costuma ser um objeto da propria partida, que vai ser destruido.
        bool Roteia(AppEntry.Screen qual)
        {
            StartCoroutine(Troca(qual));
            return true;
        }

        IEnumerator Troca(AppEntry.Screen qual)
        {
            yield return null;
            if (emPartida) EncerraPartida();
            if (qual == AppEntry.Screen.Menu) VaiParaOTitulo();
            else IniciaPartida(qual);
        }

        void MostraAtores(bool sim)
        {
            foreach (Transform t in mundo)
                if (Mundo.EhAtor(t.name) && t.gameObject.activeSelf != sim) t.gameObject.SetActive(sim);
        }

        // Monta a partida (ou o tutorial) por cima da cena, do jeito que ela esta. A camera segue de onde estiver.
        void IniciaPartida(AppEntry.Screen qual)
        {
            jaCarimbou = true;
            Partida++;
            modo = modoAnt = Modo.Fim; fimEm = -1f; arcoAtivo = false;
            if (pagina != null) pagina.Fechar();
            if (paginaFrente != null) paginaFrente.Fechar();
            if (mostra != null) mostra.transform.parent.gameObject.SetActive(false);
            if (bombaMostra != null) bombaMostra.SetActive(false);
            if (carimbo != null) carimbo.gameObject.SetActive(false);
            if (seta != null) seta.gameObject.SetActive(false);
            creditos.enabled = false;
            dica.text = "";
            StartCoroutine(ApagaLetreiro());

            // a abertura para no quadro em que esta e os personagens dela saem de cena
            tocador.Pausar();
            tocador.controlaCamera = false;
            tocador.enabled = false;
            MostraAtores(false);

            antesDaPartida.Clear();
            foreach (GameObject go in gameObject.scene.GetRootGameObjects()) antesDaPartida.Add(go);

            AppEntry.Next = qual;
            var partida = new GameObject("GameBootstrap");
            var montador = partida.AddComponent<GameBootstrap>();
            montador.config = config;
            montador.mundoPronto = mundo;
            montador.cameraPronta = cam;
            emPartida = true;
        }

        IEnumerator ApagaLetreiro()
        {
            yield return new WaitForSeconds(1.1f);
            if (letreiro != null) letreiro.enabled = false;
        }

        // Desmonta a partida: some tudo o que nasceu depois dela e a cena volta a ser a do menu.
        void EncerraPartida()
        {
            DesfazFinal(); // se a partida acabou na tela de vitoria, devolve o fundo, a nevoa e as telas escondidas
            TelaDeFim.Fechar(); // a tela de fim nunca fica por cima da partida seguinte
            foreach (GameObject go in gameObject.scene.GetRootGameObjects())
                if (!antesDaPartida.Contains(go)) Destroy(go);
            foreach (Transform filho in cam.transform)
                if (filho.name.StartsWith("Pavio do topo")) Destroy(filho.gameObject);
            Time.timeScale = 1f;
            MonkeySlot.Tensao = 0f;
            MusicaRetro.Perigo = 0f;
            emPartida = false;

            tocador.enabled = true;
            tocador.IrPara(0f);
            tocador.Pausar();
            MostraAtores(true);
            AplicaIdioma(); // devolve a pintura do menu a frente do caixote
            PoeTextura(matPagina, texLisa);
            if (letreiro != null) letreiro.enabled = false;
        }

        // Volta para a tela "aperte qualquer tecla". A camera segue de onde estiver ate a logo.
        void VaiParaOTitulo()
        {
            modo = modoAnt = Modo.Titulo; relogio = 8f; fimEm = -1f;
            camPos = cam.transform.position;
            camOlhar = cam.transform.position + cam.transform.forward * (17.5f * e);
            camFov = cam.fieldOfView;
            MusicaRetro.Tocar(MusicaRetro.Clima.Menu);
            MusicaRetro.Abafar(false);
            MusicaRetro.Volume(1f, 2.5f);
        }

        void IrPara(AppEntry.Screen qual)
        {
            jaCarimbou = true;
            modo = Modo.Fim; fimEm = -1f;
            AppEntry.GoTo(qual);
        }

        // Em que opcao o ponteiro esta: raio da camera ate a face pintada do caixote, e dali a posicao no desenho.
        int OpcaoSobOPonteiro(OpcJ[] lista, bool frente)
        {
            var rato = Mouse.current;
            if (rato == null || caixote == null || arcoAtivo) return -1;
            Vector2 p = rato.position.ReadValue();
            // a camera desenha numa imagem pequena: o raio sai da posicao relativa na tela, nao do pixel
            Ray raio = cam.ViewportPointToRay(new Vector3(p.x / Screen.width, p.y / Screen.height, 0f));
            Vector3 o = caixote.InverseTransformPoint(raio.origin), dir = caixote.InverseTransformDirection(raio.direction);
            float W = d.caixote[0], H = d.caixote[1], D = d.caixote[2];
            float zFace = frente ? D * 0.5f : -D * 0.5f;
            if (Mathf.Abs(dir.z) < 1e-5f) return -1;
            float t = (zFace - o.z) / dir.z;
            if (t <= 0f) return -1;
            Vector3 l = o + dir * t;
            float px = (frente ? 0.5f - l.x / W : 0.5f + l.x / W) * 1000f;
            float py = (1f - l.y / H) * 620f;
            for (int i = 0; i < lista.Length; i++)
            {
                float[] r = lista[i].r;
                if (px >= r[0] && px <= r[2] && py >= r[1] && py <= r[3]) return i;
            }
            return -1;
        }

        // ------------------------------------------------------------------ camera e pecas

        void Passo(float dt)
        {
            float antes = relogio; relogio += dt;
            AmbienteSelva.Mudo = modo != Modo.Cena && modo != Modo.Fim; // no menu so toca a musica
            if (modo == Modo.Cena || modo == Modo.Fim)
            {
                if (modo == Modo.Fim && fimEm > 0f && Time.time >= fimEm) { fimEm = -1f; ComecaPartida(); }
                return;
            }
            if (modo == Modo.Carimbo)
            {
                if (antes < 0.45f && relogio >= 0.45f) SomRetro.Ruido(0.35f, 0.12f, 700f, "bandpass");
                if (antes < 1.0f && relogio >= 1.0f) { SomRetro.Ruido(0.2f, 0.55f, 220f, "lowpass"); SomRetro.Tom(95f, 0.25f, "sine", 0.5f, 45f); }
                if (antes < 1.6f && relogio >= 1.6f) SomRetro.Grito(420f, 640f, 0.12f, 0.5f);
                if (antes < 1.8f && relogio >= 1.8f) SomRetro.Grito(460f, 700f, 0.12f, 0.5f);
                if (antes < 2.0f && relogio >= 2.0f) SomRetro.Grito(520f, 840f, 0.18f, 0.55f);
                if (antes < 2.3f && relogio >= 2.3f) SomRetro.Grito(400f, 560f, 0.24f, 0.45f);
                if (relogio > 4.9f) modo = Modo.Titulo; // a tampa carimbada fica na tela antes de a camera descer
            }

            // do menu para as opcoes (e de volta) a camera da meia-volta no caixote num giro so
            if (modo != modoAnt)
            {
                arcoAtivo = (modo == Modo.Opcoes && modoAnt == Modo.Menu) || (modo == Modo.Menu && modoAnt == Modo.Opcoes);
                arcoIda = modo == Modo.Opcoes; arcoK = 0f;
                modoAnt = modo;
            }
            if (arcoAtivo)
            {
                arcoK = Mathf.Min(1f, arcoK + dt / 0.85f);
                float e = Suave(arcoK), kk = arcoIda ? e : 1f - e;
                float cx = d.esquerda[0], cz = d.esquerda[2], giro = d.esquerda[3];
                float ang = giro - Mathf.PI * kk, R = Mathf.Lerp(19f, 13.3f, kk) + Mathf.Sin(Mathf.PI * kk) * 1.5f;
                camPos = V(cx + Mathf.Sin(ang) * R, 3.9f + Mathf.Sin(Mathf.PI * kk) * 2.2f, cz + Mathf.Cos(ang) * R);
                camOlhar = V(cx - Mathf.Sin(giro) * 3.6f * kk, Mathf.Lerp(3.4f, 3.15f, kk), cz - Mathf.Cos(giro) * 3.6f * kk);
                camFov = Mathf.Lerp(32f, 46f, kk);
                if (arcoK >= 1f) arcoAtivo = false;
                return;
            }

            float a = 1f - Mathf.Exp(-dt * (modo == Modo.Titulo && relogio < 7.5f ? 2.4f : 4.2f));
            if (modo == Modo.Personagem)
            {
                camPos = Vector3.Lerp(camPos, W(CamPersonagemP), a);
                camOlhar = Vector3.Lerp(camOlhar, W(CamPersonagemO), a);
                camFov = Mathf.Lerp(camFov, CamPersonagemF, a);
                return;
            }
            CamJ c = Cam(NomeDaCam());
            camPos = Vector3.Lerp(camPos, V(c.p), a);
            camOlhar = Vector3.Lerp(camOlhar, V(c.o), a);
            camFov = Mathf.Lerp(camFov, c.f, a);
        }

        string NomeDaCam()
        {
            switch (modo)
            {
                case Modo.Espera: return "espera";
                case Modo.Carimbo: return "carimbo";
                case Modo.Titulo: return "titulo";
                case Modo.Opcoes: return "opcoes";
                case Modo.Pagina: return "pagina";
                case Modo.Creditos: return "creditos";
                default: return "menu";
            }
        }

        void Desenha(float dt)
        {
            float r = relogio;
            bool noMenu = modo != Modo.Cena && modo != Modo.Fim;

            // A musica acompanha a emocao de cada trecho da abertura.
            if (modo == Modo.Cena)
            {
                float tc = tocador.Tempo;
                MusicaRetro.Tocar(tc < 7.25f ? MusicaRetro.Clima.Calmo     // chega com fome e preguica
                                : tc < 15.1f ? MusicaRetro.Clima.Duvida    // olha o caixote sem entender
                                : tc < 18.4f ? MusicaRetro.Clima.Alegria   // "sao bananas!"
                                : tc < 27.0f ? MusicaRetro.Clima.Vilao     // o aviador
                                : MusicaRetro.Clima.Tensao);               // a bituca, o pavio aceso, a roda
            }

            if (noMenu)
            {
                float bate = modo == Modo.Carimbo && r >= 1f ? Mathf.Max(0f, 1f - (r - 1f) / 0.3f) : 0f;
                tremorMostra = Mathf.Max(0f, tremorMostra - dt / 0.45f);
                bate = Mathf.Max(bate, tremorMostra); // a bomba do macaco de mostra estourou
                Vector3 p = camPos;
                p += cam.transform.right * ((Mathf.Sin(r * 0.5f) * 0.35f + Mathf.Sin(r * 70f) * 0.12f * bate) * e);
                p.y += (Mathf.Sin(r * 0.37f) * 0.12f + Mathf.Cos(r * 83f) * 0.12f * bate) * e;
                cam.transform.position = p;
                cam.transform.LookAt(camOlhar);
                cam.fieldOfView = camFov;
            }

            // carimbo: vem de tras, paira, bate na tampa, segura, sobe e sai. A tinta aparece na batida
            bool comCarimbo = modo == Modo.Carimbo && r < 2.4f;
            if (carimbo.gameObject.activeSelf != comCarimbo) carimbo.gameObject.SetActive(comCarimbo);
            if (comCarimbo)
            {
                float ch = Suave(Seg(r, 0.3f, 0.8f)), de = Mathf.Pow(Seg(r, 0.82f, 1f), 2f), so = Suave(Seg(r, 1.38f, 1.8f)), sa = Suave(Seg(r, 1.8f, 2.35f));
                float alto = (1f - de) * (1f - so) + so, k = ch * (1f - sa);
                carimbo.position = V(0f, d.tampaY + Mathf.Lerp(15f, 3.6f * (r < 1f ? 1f - de : so), k), Mathf.Lerp(-14f, 0f, k));
                carimbo.rotation = mundo.rotation * Quaternion.Euler((0.5f * (1f - k) + 0.1f * alto * k) * Mathf.Rad2Deg, 0f, -0.06f * Mathf.Sin(r * 5f) * alto * Mathf.Rad2Deg);
                carimbo.localScale = new Vector3(1f, r >= 1f && r < 1.38f ? 1f - 0.07f * Mathf.Max(0f, 1f - (r - 1f) / 0.12f) : 1f, 1f) * e;
            }
            if (noMenu) PoeTextura(matTampa, modo != Modo.Espera && (modo != Modo.Carimbo || r >= 1f) ? texEstudio : texLisa);

            // seta ao lado da opcao escolhida
            bool comSeta = seta != null && (modo == Modo.Menu || modo == Modo.Opcoes);
            if (seta != null && seta.gameObject.activeSelf != comSeta) seta.gameObject.SetActive(comSeta);
            if (comSeta)
            {
                float W = d.caixote[0], H = d.caixote[1], D = d.caixote[2];
                bool frente = modo == Modo.Menu;
                float[] q = frente ? d.menu[sel].r : d.opcoes[selO].r;
                float x3 = ((q[0] - 14f) / 1000f - 0.5f) * W + Mathf.Sin(r * 7f) * 0.08f; // posicao no eixo do three.js
                float y = (1f - (q[1] + q[3]) * 0.5f / 620f) * H;
                seta.localPosition = frente ? new Vector3(-x3, y, D * 0.5f + 0.2f) : new Vector3(x3, y, -D * 0.5f - 0.2f);
                seta.localScale = frente ? Vector3.one : new Vector3(-1f, 1f, -1f);
            }

            // a bomba de mostra acompanha a mao do macaco de mostra
            if (modo == Modo.Personagem && bombaMostra != null) CicloDaMostra(dt);

            // creditos no chao
            Color cc = matCreditos.color;
            cc.a = Mathf.Lerp(cc.a, modo == Modo.Creditos ? 1f : 0f, 1f - Mathf.Exp(-dt * 7f));
            matCreditos.color = cc;
            creditos.enabled = cc.a > 0.02f;

            dica.text = Dica();
            Color cd = dica.color; cd.a = 0.55f + 0.45f * Mathf.Sin(r * 4f); dica.color = cd;
            letreiro.enabled = (modo == Modo.Cena || modo == Modo.Fim) && (tocador.MostrarTitulo || modo == Modo.Fim);
        }

        string Dica()
        {
            switch (modo)
            {
                case Modo.Espera: return T("Clique para começar", "Click to start");
                case Modo.Titulo: return T("Clique ou aperte qualquer tecla", "Click or press any key");
                case Modo.Menu:
                    return "<size=24>" + (GameSettings.Played ? T("F3 (teste): JÁ JOGOU — sem história", "F3 (test): PLAYED — no story") : T("F3 (teste): PRIMEIRA VEZ — história inteira", "F3 (test): FIRST TIME — full story")) + "</size>\n" +
                        T("Clique numa opção · ou setas e Enter", "Click an option · or arrows and Enter");
                case Modo.Opcoes: return T("Clique numa opção · Esc volta", "Click an option · Esc goes back");
                case Modo.Pagina:
                    if (perguntando) return T("Clique numa resposta · Esc volta", "Click an answer · Esc goes back");
                    goto case Modo.Personagem;
                case Modo.Personagem: return T("Clique à esquerda ou à direita da linha para mudar · Esc volta", "Click left or right of the line to change · Esc goes back");
                case Modo.Creditos: return T("Clique para voltar", "Click to go back");
                case Modo.Cena: return tocador.Tempo < 6f ? T("Enter pula a abertura", "Enter skips the intro") : "";
                default: return "";
            }
        }
    }
}
