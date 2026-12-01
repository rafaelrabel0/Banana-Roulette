using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace BananaRoulette
{
    /// <summary>
    /// Teste do executavel sem teclado nem mouse de verdade. So liga com o argumento de linha de comando:
    ///
    ///     "Banana Roulette.exe" -teste-automatico -teste-pasta C:\alguma\pasta
    ///
    /// Passa pelo menu como quem joga pela primeira vez, responde "jogar" na pergunta do tutorial, deixa a historia
    /// tocar, entra na partida, aperta F4 por dentro do Input System (vence na hora) e acompanha a cena de vitoria.
    /// Tira fotos em cada etapa e escreve no Player.log o que carregou (modelos, animacoes, shaders). No fim fecha o
    /// jogo. Sem o argumento, nao faz nada. Nasceu do defeito de 01/12/2026 (roda sem macacos so no executavel).
    /// </summary>
    public class TesteAutomatico : MonoBehaviour
    {
        string pasta;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Liga()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-teste-automatico") < 0) return;
            var go = new GameObject("Teste automatico");
            DontDestroyOnLoad(go);
            var t = go.AddComponent<TesteAutomatico>();
            int p = System.Array.IndexOf(args, "-teste-pasta");
            t.pasta = p >= 0 && p + 1 < args.Length ? args[p + 1] : Application.persistentDataPath;
        }

        void Foto(string nome)
        {
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(pasta, "teste-" + nome + ".png"));
            Debug.Log("[teste] foto " + nome + " | etapa do final '" + MenuAbertura.EtapaDoFinal + "' | " + Contagem());
        }

        static string Contagem()
        {
            int macacos3D = FindObjectsByType<MacacoVisual>(FindObjectsSortMode.None).Length;
            int lugares = FindObjectsByType<MonkeySlot>(FindObjectsSortMode.None).Length;
            var gm = FindFirstObjectByType<GameManager>();
            return "macacos 3D " + macacos3D + ", lugares na roda " + lugares + ", partida " + (gm != null ? gm.Current.ToString() : "nenhuma") +
                   ", tela de fim " + TelaDeFim.Ativa;
        }

        static string Tem(string shader) { return shader + " " + (Shader.Find(shader) != null ? "sim" : "NAO"); }

        static string Diagnostico()
        {
            var modelo = Resources.Load<GameObject>("Jogo/macaco-jogo");
            var clipes = Resources.LoadAll<AnimationClip>("Jogo/macaco-jogo");
            var json = Resources.Load<TextAsset>("Jogo/macaco-jogo");
            var abertura = FindFirstObjectByType<AberturaPlayer>();
            string anim = "sem AberturaPlayer";
            if (abertura != null)
            {
                var a = abertura.animacaoLegada;
                anim = a == null ? "animacaoLegada nula" : "clipes na historia " + a.GetClipCount() + ", clipe " + (a.clip != null ? a.clip.name + " " + a.clip.length.ToString("F1") + " s" : "nulo");
            }
            return "macaco-jogo: modelo " + (modelo != null) + ", clipes " + clipes.Length + ", json " + (json != null) + " | " + anim +
                   " | shaders: " + Tem("BananaRoulette/Retro") + ", " + Tem("Sprites/Default") + ", " + Tem("UI/Default") + ", " +
                   Tem("Universal Render Pipeline/Lit") + ", " + Tem("Universal Render Pipeline/Unlit");
        }

        // Aperta e solta uma tecla pelo Input System, dentro do jogo (nao passa pelo Windows).
        static IEnumerator Aperta(Key tecla)
        {
            var k = Keyboard.current;
            if (k == null) { Debug.Log("[teste] sem teclado no Input System"); yield break; }
            InputSystem.QueueStateEvent(k, new KeyboardState(tecla));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(k, new KeyboardState());
            yield return null;
        }

        IEnumerator Start()
        {
            Debug.Log("[teste] comecou; fotos em " + pasta);
            while (MenuAbertura.Atual == null) yield return null;
            yield return new WaitForSeconds(4f);
            Debug.Log("[teste] " + Diagnostico());
            Foto("1-titulo");

            var menu = MenuAbertura.Atual;
            GameSettings.SetPlayed(false); // como num computador novo: historia inteira
            menu.IrParaModo("Menu");
            yield return new WaitForSeconds(3f);
            Foto("2-menu");
            Debug.Log("[teste] antes do JOGAR: ja jogou = " + GameSettings.Played);
            menu.Escolhe(0, true); // JOGAR
            yield return new WaitForSeconds(2f);
            Foto("3-pergunta");
            if (FindFirstObjectByType<GameManager>() != null) Debug.Log("[teste] o JOGAR foi direto para a partida (sem historia)");
            else if (menu.Pagina != null && menu.Pagina.AoEscolher != null) { Debug.Log("[teste] respondendo 'jogar' na pergunta"); menu.Pagina.AoEscolher("jogar"); }
            else Debug.Log("[teste] nao apareceu a pergunta do tutorial");

            var abertura = FindFirstObjectByType<AberturaPlayer>();
            for (int i = 0; i < 6 && FindFirstObjectByType<GameManager>() == null; i++)
            {
                yield return new WaitForSeconds(7f);
                Debug.Log("[teste] historia: tocando " + (abertura != null && abertura.Tocando) + ", tempo " + (abertura != null ? abertura.Tempo.ToString("F1") : "-"));
                Foto("4-historia-" + i);
            }

            float limite = Time.time + 30f;
            while (FindFirstObjectByType<GameManager>() == null && Time.time < limite) yield return null;
            yield return new WaitForSeconds(8f);
            Foto("5-partida");
            Debug.Log("[teste] " + Diagnostico());

            yield return Aperta(Key.F4);
            Debug.Log("[teste] F4 apertado");
            string vista = "";
            limite = Time.time + 45f;
            while (Time.time < limite)
            {
                string e = MenuAbertura.EtapaDoFinal;
                if (e != vista) { vista = e; if (e == "avRi" || e == "avPavio" || e == "olha" || e == "fim") Foto("6-final-" + e); }
                if (e == "fim" && TelaDeFim.Ativa) break;
                yield return null;
            }
            yield return new WaitForSeconds(3f);
            Foto("7-voce-ganhou");

            // o tutorial tambem monta a roda por codigo: confere que nasce inteiro
            AppEntry.GoTo(AppEntry.Screen.Tutorial);
            yield return new WaitForSeconds(8f);
            Foto("8-tutorial");
            yield return new WaitForSeconds(8f);
            Foto("9-tutorial");
            yield return new WaitForSeconds(1f);
            Debug.Log("[teste] fim");
            Application.Quit();
        }
    }
}
