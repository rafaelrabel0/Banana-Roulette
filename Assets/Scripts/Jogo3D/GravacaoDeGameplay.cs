using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BananaRoulette
{
    /// <summary>
    /// Grava um video de gameplay de dentro do jogo. So liga com o argumento:
    ///
    ///     "Banana Roulette.exe" -gravar-gameplay C:\pasta\de\saida
    ///
    /// O jogo roda em tempo "de gravacao" (Time.captureFramerate = 30): cada quadro vale 1/30 s, nao importa quanto
    /// demore para salvar. Salva cada quadro em JPG (q00000.jpg...) e o som do jogo em audio.wav (AudioRenderer:
    /// enquanto grava, nada sai nas caixas de som). Um piloto automatico joga no lugar da pessoa: digita as setas,
    /// escolhe para quem passar, pega e usa poderes, manda emojis. Em marcas.txt fica o quadro de cada momento
    /// (historia, partida, explosoes, poderes, etapas da vitoria), para montar os videos depois com o ffmpeg:
    ///
    ///     ffmpeg -framerate 30 -i q%05d.jpg -i audio.wav -c:v libx264 -pix_fmt yuv420p -crf 18 -c:a aac gameplay.mp4
    ///
    /// Com -gravar-vitrine (no lugar de -gravar-gameplay) o roteiro e outro, feito para o comercial: abre a tela de
    /// PERSONAGEM e troca pelo, chapeu, oculos, brinco e cor da bomba; depois entra na partida e da ao jogador um poder
    /// de cada vez (ataques quando um bot esta com a bomba, ajudas quando a bomba esta com ele), usando cada um.
    ///
    /// Sem o argumento, nao faz nada.
    /// </summary>
    public class GravacaoDeGameplay : MonoBehaviour
    {
        const int Fps = 30;
        const float LimiteDaPartida = 240f; // passou disso, F4 (vence na hora) para o video nao ficar longo demais

        static readonly Key[] Emojis = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 };
        static readonly PowerUp[] Vitrine =
        {
            PowerUp.Cola, PowerUp.PavioMolhado, PowerUp.Nevoa, PowerUp.VidaExtra, PowerUp.Invertido,
            PowerUp.MeiaSequencia, PowerUp.PavioCurto, PowerUp.PasseRelampago, PowerUp.Dobrada
        };

        string pasta;
        int quadro, canais;
        bool acabou, vitrine;
        BinaryWriter wav;
        long amostras;
        StreamWriter marcas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Liga()
        {
            string[] a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, "-gravar-gameplay");
            int v = System.Array.IndexOf(a, "-gravar-vitrine");
            int j = v >= 0 ? v : i;
            if (j < 0 || j + 1 >= a.Length) return;
            var go = new GameObject("Gravacao de gameplay");
            DontDestroyOnLoad(go);
            var g = go.AddComponent<GravacaoDeGameplay>();
            g.pasta = a[j + 1];
            g.vitrine = v >= 0;
        }

        void Awake() { Time.captureFramerate = Fps; }

        void Marca(string o_que)
        {
            if (marcas == null) return;
            marcas.WriteLine(quadro + "\t" + (quadro / (float)Fps).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "\t" + o_que);
            marcas.Flush();
            Debug.Log("[gravacao] quadro " + quadro + ": " + o_que);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(pasta);
            marcas = new StreamWriter(Path.Combine(pasta, "marcas.txt"));
            canais = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            AbreWav(Path.Combine(pasta, "audio.wav"), AudioSettings.outputSampleRate, canais);
            AudioRenderer.Start();
            StartCoroutine(GravaQuadros());
            StartCoroutine(Vigia());
            yield return vitrine ? RoteiroVitrine() : Roteiro();
            Marca("fim");
            acabou = true;
            yield return null;
            yield return null;
            AudioRenderer.Stop();
            FechaWav();
            marcas.Close(); marcas = null;
            File.WriteAllText(Path.Combine(pasta, "pronto.txt"), quadro + " quadros, " + Screen.width + "x" + Screen.height);
            Application.Quit();
        }

        // ------------------------------------------------------------------ gravacao

        IEnumerator GravaQuadros()
        {
            var fimDoQuadro = new WaitForEndOfFrame();
            while (!acabou)
            {
                yield return fimDoQuadro;
                Texture2D foto = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(pasta, "q" + quadro.ToString("D5") + ".jpg"), foto.EncodeToJPG(90));
                Destroy(foto);
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                if (n > 0)
                {
                    var som = new NativeArray<float>(n * canais, Allocator.Temp);
                    AudioRenderer.Render(som);
                    for (int k = 0; k < som.Length; k++) wav.Write((short)Mathf.Clamp(som[k] * 32767f, -32768f, 32767f));
                    amostras += som.Length;
                    som.Dispose();
                }
                quadro++;
            }
        }

        void AbreWav(string arquivo, int taxa, int nCanais)
        {
            wav = new BinaryWriter(File.Create(arquivo));
            wav.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); wav.Write(0);
            wav.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); wav.Write(16);
            wav.Write((short)1); wav.Write((short)nCanais); wav.Write(taxa);
            wav.Write(taxa * nCanais * 2); wav.Write((short)(nCanais * 2)); wav.Write((short)16);
            wav.Write(System.Text.Encoding.ASCII.GetBytes("data")); wav.Write(0);
        }

        void FechaWav()
        {
            long bytes = amostras * 2;
            wav.Seek(4, SeekOrigin.Begin); wav.Write((int)(36 + bytes));
            wav.Seek(40, SeekOrigin.Begin); wav.Write((int)bytes);
            wav.Close();
        }

        // ------------------------------------------------------------------ marcas

        // Anota explosoes, poderes e etapas da vitoria enquanto a gravacao corre.
        IEnumerator Vigia()
        {
            int vivosAntes = -1, bolsaAntes = 0;
            PowerUp primeiro = PowerUp.Nenhum;
            string etapa = "";
            bool telaFim = false;
            while (!acabou)
            {
                var gm = FindFirstObjectByType<GameManager>();
                if (gm != null)
                {
                    int vivos = gm.AliveCount;
                    if (vivosAntes > 0 && vivos < vivosAntes) Marca("explosao (" + vivos + " vivos)");
                    vivosAntes = vivos;
                    MonkeySlot eu = null;
                    foreach (var s in FindObjectsByType<MonkeySlot>(FindObjectsSortMode.None)) if (s.IsHuman) eu = s;
                    if (eu != null)
                    {
                        if (eu.Bolsa.Count > bolsaAntes) Marca("pegou poder " + eu.Bolsa[eu.Bolsa.Count - 1]);
                        if (eu.Bolsa.Count < bolsaAntes) Marca("usou poder " + primeiro);
                        bolsaAntes = eu.Bolsa.Count;
                        primeiro = eu.Bolsa.Count > 0 ? eu.Bolsa[0] : PowerUp.Nenhum;
                    }
                }
                if (MenuAbertura.EtapaDoFinal != etapa) { etapa = MenuAbertura.EtapaDoFinal; if (etapa != "") Marca("vitoria: " + etapa); }
                if (TelaDeFim.Ativa != telaFim) { telaFim = TelaDeFim.Ativa; if (telaFim) Marca("tela de fim"); }
                yield return null;
            }
        }

        // ------------------------------------------------------------------ roteiro

        static IEnumerator Espera(float s) { yield return new WaitForSeconds(s); }

        // Aperta e solta uma tecla pelo Input System, dentro do jogo.
        static IEnumerator Aperta(Key tecla)
        {
            var k = Keyboard.current;
            if (k == null) yield break;
            InputSystem.QueueStateEvent(k, new KeyboardState(tecla));
            yield return null;
            InputSystem.QueueStateEvent(k, new KeyboardState());
            yield return null;
        }

        static int Indice(Aparencia.Item[] lista, string id)
        {
            for (int i = 0; i < lista.Length; i++) if (lista[i].id == id) return i;
            return 0;
        }

        IEnumerator Roteiro()
        {
            while (MenuAbertura.Atual == null) yield return null;
            var menu = MenuAbertura.Atual;
            // como quem abre o jogo pela primeira vez, com o macaco arrumado para o video
            GameSettings.SetPlayed(false);
            GameSettings.SetHat(Indice(Aparencia.Chapeus, "fone"));
            GameSettings.SetGlasses(1);
            GameSettings.SetEarring(1);
            Marca("tela inicial");
            yield return Espera(3.5f);
            yield return Aperta(Key.Enter);
            yield return Espera(3f);
            yield return Aperta(Key.Enter);
            yield return Espera(1f);
            menu.IrParaModo("Menu");
            Marca("menu");
            yield return Espera(3.5f);
            menu.Escolhe(0, true); // JOGAR
            Marca("pergunta do tutorial");
            yield return Espera(2.5f);
            if (FindFirstObjectByType<GameManager>() == null && menu.Pagina != null && menu.Pagina.AoEscolher != null)
            {
                menu.Pagina.AoEscolher("jogar");
                Marca("historia");
            }

            GameManager gm = null;
            while ((gm = FindFirstObjectByType<GameManager>()) == null) yield return null;
            Marca("partida");
            StartCoroutine(Piloto());
            float inicio = Time.time;
            while (gm != null && gm.Current != GameManager.State.GameOver && Time.time - inicio < LimiteDaPartida) yield return null;
            if (gm != null && gm.Current != GameManager.State.GameOver)
            {
                Marca("F4 (limite de tempo)");
                yield return Aperta(Key.F4);
            }

            float t = Time.time;
            while (!(MenuAbertura.EtapaDoFinal == "fim" && TelaDeFim.Ativa) && Time.time - t < 45f) yield return null;
            yield return Espera(14f); // o macaco comendo banana em laco, com "VOCE GANHOU"
        }

        IEnumerator RoteiroVitrine()
        {
            while (MenuAbertura.Atual == null) yield return null;
            var menu = MenuAbertura.Atual;
            GameSettings.SetPlayed(true); // ja jogou: o JOGAR vai direto para a roda, sem a historia
            GameSettings.SetFur(0); GameSettings.SetHat(0); GameSettings.SetGlasses(0); GameSettings.SetEarring(0); GameSettings.SetBomb(0);
            yield return Espera(2f);
            menu.IrParaModo("Menu");
            yield return Espera(3f);
            Marca("personagem");
            menu.Ativar("personagem");
            yield return Espera(2.5f);
            // pelo (2x), cabeca (4x: palha, bone, cartola, fone), oculos (2x), brinco (1x), bomba (2x: verde, podre)
            Key d = Key.RightArrow, b = Key.DownArrow;
            Key[] passos = { d, d, b, d, d, d, d, b, d, d, b, d, b, d, d };
            foreach (Key k in passos)
            {
                yield return Aperta(k);
                if (k == d) Marca("personagem: troca");
                yield return Espera(k == b ? 0.35f : 0.75f);
            }
            yield return Espera(1.5f);
            Marca("fim do personagem");
            yield return Aperta(Key.Escape);
            yield return Espera(2f);
            menu.IrParaModo("Menu");
            yield return Espera(1f);
            menu.Escolhe(0, true); // JOGAR

            GameManager gm = null;
            while ((gm = FindFirstObjectByType<GameManager>()) == null) yield return null;
            Marca("partida");
            StartCoroutine(Piloto());
            float inicio = Time.time;
            int i = 0;
            while (i < Vitrine.Length && Time.time - inicio < 180f && gm != null && gm.Current != GameManager.State.GameOver)
            {
                MonkeySlot meu = null;
                foreach (var s in FindObjectsByType<MonkeySlot>(FindObjectsSortMode.None)) if (s.IsHuman) meu = s;
                bool ataque = PowerUps.EhAtaque(Vitrine[i]);
                // ataque: so quando um bot esta com a bomba; ajuda: so quando a bomba esta comigo
                if (meu != null && meu.IsAlive && meu.Bolsa.Count == 0 && gm.Current == GameManager.State.Holding && ataque != gm.BombaComJogador)
                {
                    yield return Espera(0.8f);
                    if (gm.Current == GameManager.State.Holding && ataque != gm.BombaComJogador)
                    {
                        gm.DarPoder(meu, Vitrine[i]);
                        Marca("deu poder " + Vitrine[i]);
                        yield return Espera(0.6f);
                        yield return Aperta(Key.Space);
                        i++;
                        yield return Espera(3.5f); // deixa a cena do poder acontecer
                    }
                }
                yield return null;
            }
            yield return Espera(4f);
        }

        // ------------------------------------------------------------------ piloto automatico

        static ArrowDirection Oposta(ArrowDirection d)
        {
            switch (d)
            {
                case ArrowDirection.Left: return ArrowDirection.Right;
                case ArrowDirection.Right: return ArrowDirection.Left;
                case ArrowDirection.Up: return ArrowDirection.Down;
                default: return ArrowDirection.Up;
            }
        }

        static IEnumerator Seta(PlayerInputHandler eu, ArrowDirection d)
        {
            if (eu.Invertido) d = Oposta(d); // ataque "comandos invertidos": aperta o contrario, como uma pessoa faria
            Key k = d == ArrowDirection.Left ? Key.LeftArrow : d == ArrowDirection.Right ? Key.RightArrow : d == ArrowDirection.Up ? Key.UpArrow : Key.DownArrow;
            yield return Aperta(k);
        }

        IEnumerator Piloto()
        {
            float proximoEmoji = Time.time + 5f;
            while (!acabou)
            {
                var gm = FindFirstObjectByType<GameManager>();
                var eu = FindFirstObjectByType<PlayerInputHandler>();
                MonkeySlot meu = null;
                foreach (var s in FindObjectsByType<MonkeySlot>(FindObjectsSortMode.None)) if (s.IsHuman) meu = s;
                if (gm == null || eu == null || meu == null || gm.Current == GameManager.State.GameOver) { yield return null; continue; }

                if (Time.time > proximoEmoji)
                {
                    proximoEmoji = Time.time + Random.Range(6f, 11f);
                    yield return Aperta(Random.value < 0.25f ? Key.E : Emojis[Random.Range(0, Emojis.Length)]);
                }

                if (eu.Ativo && gm.BombaComJogador)
                {
                    yield return Espera(Random.Range(0.35f, 0.6f)); // tempo de reacao
                    // poder que ajuda: usa com a bomba na mao
                    if (!vitrine && meu.Guardado != PowerUp.Nenhum && !PowerUps.EhAtaque(meu.Guardado) && Random.value < 0.8f)
                    {
                        yield return Aperta(Key.Space);
                        yield return Espera(0.8f);
                    }
                    // pega o poder oferecido, antes de comecar a bomba
                    var oferta = eu.OfertaDaVez;
                    if (!vitrine && eu.Ativo && oferta != null && oferta.Count > 0 && eu.ProgressoAtual == 0 && meu.Bolsa.Count < MonkeySlot.MaxNaBolsa && Random.value < 0.85f)
                    {
                        var copia = new List<ArrowDirection>(oferta);
                        foreach (var d in copia) { yield return Seta(eu, d); yield return Espera(Random.Range(0.14f, 0.24f)); }
                        yield return Espera(0.3f);
                    }
                    // a sequencia da bomba
                    int teclas = 0;
                    while (eu != null && eu.Ativo && !eu.IsChoosingSide && gm.BombaComJogador && teclas < 40)
                    {
                        if (Time.time < eu.TravadoAte) { yield return null; continue; } // ataque "cola"
                        var seq = eu.SequenciaDaVez;
                        int p = eu.ProgressoAtual;
                        if (seq == null || p >= seq.Count) break;
                        yield return Seta(eu, seq[p]);
                        teclas++;
                        yield return Espera(Random.Range(0.15f, 0.27f));
                    }
                    if (eu != null && eu.Ativo && eu.IsChoosingSide)
                    {
                        yield return Espera(Random.Range(0.2f, 0.45f));
                        yield return Aperta(Random.value < 0.5f ? Key.LeftArrow : Key.RightArrow);
                    }
                    yield return Espera(0.5f);
                }
                else
                {
                    // um bot com a bomba e eu com poder de ataque: usa nele
                    if (!vitrine && meu.Guardado != PowerUp.Nenhum && PowerUps.EhAtaque(meu.Guardado) && gm.Current == GameManager.State.Holding && Random.value < 0.02f)
                    {
                        yield return Aperta(Key.Space);
                        yield return Espera(2f);
                    }
                    yield return null;
                }
            }
        }
    }
}
