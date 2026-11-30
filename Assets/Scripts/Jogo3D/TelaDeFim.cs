using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BananaRoulette
{
    /// <summary>
    /// A tela de fim: aparece no alto da tela, sem tampar a roda, para o jogador poder continuar olhando a partida.
    ///
    /// QUANDO O JOGADOR SAI DA RODA (game over), no meio da partida:
    ///   - o titulo, com um maco de dinamite 3D atras e o pavio queimando;
    ///   - tres botoes: NOVA PARTIDA, ASSISTIR, MENU;
    ///   - se ninguem aperta nada, o pavio chega ao fim, a dinamite estoura e a partida nova comeca sozinha;
    ///   - NOVA PARTIDA estoura a dinamite na hora: a explosao e a passagem para a partida nova;
    ///   - ASSISTIR tira a tela e para o pavio; fica so um lembrete pequeno. Quando a partida acabar, a tela volta;
    ///   - MENU tira a tela e a camera anda ate a logo, como no "sair da partida" do menu.
    ///
    /// QUANDO A PARTIDA ACABA: mesmo desenho, sem o botao ASSISTIR. Se o jogador venceu, nao ha pavio correndo.
    ///
    /// Enter = nova partida. Esc abre o menu da partida (que esconde esta tela enquanto estiver aberto).
    /// </summary>
    public class TelaDeFim : MonoBehaviour
    {
        const float TempoDoPavio = 14f;

        static TelaDeFim atual;
        /// <summary>Ha uma tela de fim montada (visivel ou so com o lembrete)?</summary>
        public static bool Ativa { get { return atual != null; } }

        GameObject painel, lembrete, raizBomba;
        Camera camBomba;
        RenderTexture tela;
        BananaCarrier pavio;
        Text contagem;
        Image clarao;
        float queimado;
        bool correndo, assistindo, saindo, suspensa;

        /// <summary>Monta (ou troca) a tela de fim.</summary>
        public static void Mostrar(Transform hud, string titulo, Color cor, bool pavioCorrendo, bool podeAssistir)
        {
            if (atual != null) Destroy(atual.gameObject);
            var go = new GameObject("Tela de fim", typeof(RectTransform));
            go.transform.SetParent(hud, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            atual = go.AddComponent<TelaDeFim>();
            atual.Monta(titulo, cor, pavioCorrendo, podeAssistir);
        }

        /// <summary>O menu da partida abriu ou fechou: a tela de fim sai da frente e o pavio espera.</summary>
        public static void Suspender(bool sim)
        {
            if (atual == null) return;
            atual.suspensa = sim;
            atual.Arruma();
        }

        static string T(string pt, string en) { return Loc.Current == Language.Portuguese ? pt : en; }

        static Text Contorno(Text t, float d)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.95f); o.effectDistance = new Vector2(d, -d);
            return t;
        }

        void Monta(string titulo, Color cor, bool pavioCorrendo, bool podeAssistir)
        {
            correndo = pavioCorrendo;

            painel = new GameObject("Painel", typeof(RectTransform));
            painel.transform.SetParent(transform, false);
            var prt = (RectTransform)painel.transform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = prt.offsetMax = Vector2.zero;

            // a dinamite 3D: um maco de verdade, la embaixo do chao, filmado por uma camera propria para uma imagem
            if (pavioCorrendo) MontaBomba();
            if (tela != null)
            {
                var foto = new GameObject("Dinamite", typeof(RectTransform), typeof(RawImage));
                foto.transform.SetParent(painel.transform, false);
                var frt = (RectTransform)foto.transform;
                frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0.5f, 1f);
                frt.anchoredPosition = new Vector2(40f, -150f); frt.sizeDelta = new Vector2(900f, 450f);
                var img = foto.GetComponent<RawImage>(); img.texture = tela; img.raycastTarget = false;
            }

            Text t = Contorno(UiFactory.CreateText(painel.transform, "Titulo", titulo, 104, TextAnchor.MiddleCenter, cor), 4f);
            t.fontStyle = FontStyle.Bold;
            UiFactory.Anchor(t, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(1700f, 140f));

            // botoes
            string[] nomes = podeAssistir
                ? new[] { T("NOVA PARTIDA", "NEW MATCH"), T("ASSISTIR", "WATCH"), "MENU" }
                : new[] { T("NOVA PARTIDA", "NEW MATCH"), "MENU" };
            float largura = 330f, vao = 28f, x0 = -((nomes.Length - 1) * (largura + vao)) * 0.5f;
            for (int i = 0; i < nomes.Length; i++)
            {
                Text rotulo;
                bool principal = i == 0;
                var b = UiFactory.CreateButton(painel.transform, "Botao " + nomes[i], nomes[i], new Vector2(largura, 78f), 32,
                    principal ? (Color)new Color32(0xF2, 0xC8, 0x4B, 0xFF) : (Color)new Color32(0x24, 0x18, 0x0A, 0xE6),
                    principal ? (Color)new Color32(0x24, 0x18, 0x0A, 0xFF) : Palette.BananaYellow, out rotulo);
                rotulo.fontStyle = FontStyle.Bold;
                UiFactory.Anchor(b, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x0 + i * (largura + vao), -470f), new Vector2(largura, 78f));
                string qual = nomes[i];
                if (i == 0) b.onClick.AddListener(NovaPartida);
                else if (qual == "MENU") b.onClick.AddListener(Menu);
                else b.onClick.AddListener(Assistir);
            }

            contagem = Contorno(UiFactory.CreateText(painel.transform, "Contagem", "", 28, TextAnchor.MiddleCenter, Color.white), 2f);
            UiFactory.Anchor(contagem, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(1400f, 40f));

            // lembrete pequeno para quem escolheu assistir
            var l = Contorno(UiFactory.CreateText(transform, "Lembrete", T("Você está assistindo  ·  Enter: nova partida  ·  Esc: menu", "You are watching  ·  Enter: new match  ·  Esc: menu"), 26, TextAnchor.MiddleCenter, Color.white), 2f);
            UiFactory.Anchor(l, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -182f), new Vector2(1400f, 40f));
            lembrete = l.gameObject; lembrete.SetActive(false);

            // clarao da explosao que leva para a partida nova
            var c = new GameObject("Clarao", typeof(RectTransform), typeof(Image));
            c.transform.SetParent(transform, false);
            var crt = (RectTransform)c.transform; crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = crt.offsetMax = Vector2.zero;
            clarao = c.GetComponent<Image>(); clarao.color = new Color(1f, 0.9f, 0.5f, 0f); clarao.raycastTarget = false;

            SomRetro.Tom(196f, 0.5f, "sawtooth", 0.12f, 98f); // a nota grave do fim
        }

        void MontaBomba()
        {
            raizBomba = new GameObject("Dinamite da tela de fim");
            raizBomba.transform.position = new Vector3(0f, -400f, 0f);
            raizBomba.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            pavio = BananaCarrier.Montar3D(raizBomba, 1f, GameSettings.Bomb);
            if (pavio == null) { Destroy(raizBomba); raizBomba = null; return; }
            pavio.UpdateFuseVisual(0f);

            tela = new RenderTexture(768, 384, 16, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Point };
            var go = new GameObject("Camera da tela de fim");
            go.transform.SetParent(raizBomba.transform, false);
            camBomba = go.AddComponent<Camera>();
            camBomba.orthographic = true; camBomba.orthographicSize = 2.1f;
            camBomba.clearFlags = CameraClearFlags.SolidColor; camBomba.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camBomba.nearClipPlane = 0.05f; camBomba.farClipPlane = 60f; camBomba.allowHDR = false; camBomba.allowMSAA = false;
            Vector3 de = new Vector3(0.25f, 0.45f, -1f).normalized;
            camBomba.transform.position = raizBomba.transform.position + new Vector3(-0.9f, 0f, 0f) + de * 20f;
            camBomba.transform.rotation = Quaternion.LookRotation(-de, Vector3.up);
            camBomba.targetTexture = tela;
        }

        void Arruma()
        {
            bool visivel = !suspensa && !assistindo && !saindo;
            if (painel != null && painel.activeSelf != visivel) painel.SetActive(visivel);
            if (lembrete != null) lembrete.SetActive(assistindo && !suspensa && !saindo);
        }

        void Update()
        {
            if (saindo || suspensa) return;
            var tec = Keyboard.current;
            if (tec != null && (tec.enterKey.wasPressedThisFrame || tec.numpadEnterKey.wasPressedThisFrame)) { NovaPartida(); return; }

            if (raizBomba != null) raizBomba.transform.Rotate(0f, 0f, Mathf.Sin(Time.unscaledTime * 9f) * 14f * Time.unscaledDeltaTime, Space.Self); // treme de leve

            if (!correndo || assistindo || pavio == null) return;
            queimado += Time.unscaledDeltaTime / TempoDoPavio;
            pavio.UpdateFuseVisual(Mathf.Clamp01(queimado));
            int falta = Mathf.CeilToInt((1f - queimado) * TempoDoPavio);
            if (contagem != null) contagem.text = T("Nova partida em " + falta + " s", "New match in " + falta + " s");
            if (queimado >= 1f) NovaPartida();
        }

        void Assistir()
        {
            SomRetro.Tom(300f, 0.08f, "square", 0.05f);
            assistindo = true;
            Arruma();
        }

        void Menu()
        {
            if (saindo) return;
            SomRetro.Tom(300f, 0.08f, "square", 0.05f);
            saindo = true;
            Arruma();
            PausaNoCaixote.SairParaALogo(); // a camera anda ate a logo, como no "sair da partida"
        }

        void NovaPartida()
        {
            if (saindo) return;
            saindo = true;
            StartCoroutine(Estoura());
        }

        // A dinamite estoura: clarao na tela inteira, estrondo, e a partida nova comeca por baixo dele.
        IEnumerator Estoura()
        {
            if (painel != null) painel.SetActive(false);
            if (lembrete != null) lembrete.SetActive(false);
            SomRetro.Ruido(0.7f, 0.7f, 180f, "lowpass");
            SomRetro.Tom(90f, 0.5f, "sine", 0.6f, 35f);
            var tremor = FindFirstObjectByType<CameraShake>();
            if (tremor != null) tremor.Shake(0.35f, 0.4f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.22f)
            {
                clarao.color = Color.Lerp(new Color(1f, 0.97f, 0.8f, 0f), new Color(1f, 0.72f, 0.2f, 1f), t);
                yield return null;
            }
            clarao.color = new Color(1f, 0.72f, 0.2f, 1f);
            yield return new WaitForSecondsRealtime(0.12f);
            AppEntry.GoTo(AppEntry.Screen.Game);
        }

        void OnDestroy()
        {
            if (atual == this) atual = null;
            if (camBomba != null) camBomba.targetTexture = null;
            if (raizBomba != null) Destroy(raizBomba);
            if (tela != null) tela.Release();
        }
    }
}
