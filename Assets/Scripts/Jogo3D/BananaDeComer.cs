using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BananaRoulette
{
    /// <summary>
    /// A banana que o macaco come na tela de vitoria. Fica presa no punho dele (no "PontoBanana" do modelo) e muda de
    /// estado nos instantes certos da animacao "comeBanana": descascada ate a metade, mordida (falta um pedaco),
    /// descascada mais um pouco (e sobe na mao), mordida de novo, ate sobrar so a casca, que ele segura pela ponta
    /// dos dedos, joga para o lado, e entao aparece outra banana inteira na mao.
    ///
    /// O modelo, Resources/Jogo/banana-descascada.glb, e uma banana de 8 gomos em corrente. Cada gomo tem a casca
    /// ("Casca_i"), a polpa ("Polpa_i") e a marca de mordida ("Mordida_i"); as abas da casca aberta existem em tres
    /// alturas ("Abas_4", "Abas_2", "Abas_1"); "CascaVazia" e a casca mole pendurada. Aqui so se liga e desliga pecas.
    /// Os instantes vem do macaco-jogo.json (bananaT / bananaE), escritos pela previa junto com a animacao.
    /// </summary>
    public class BananaDeComer : MonoBehaviour
    {
        const string Clipe = "comeBanana";
        const int Gomos = 8;

        struct Estado
        {
            public int casca, polpa; public bool marca; public float sobe;
            public Estado(int casca, int polpa, bool marca, float sobe) { this.casca = casca; this.polpa = polpa; this.marca = marca; this.sobe = sobe; }
        }

        // nome -> gomos com a casca fechada, ate que gomo vai a polpa, tem marca de mordida, quanto sobe na mao
        static readonly Dictionary<string, Estado> Estados = new Dictionary<string, Estado>
        {
            { "inteira", new Estado(8, 8, false, 0f) },
            { "descasca1", new Estado(4, 8, false, 0f) }, { "mordida1", new Estado(4, 6, true, 0f) },
            { "descasca2", new Estado(2, 6, true, 0.45f) }, { "mordida2", new Estado(2, 4, true, 0.45f) },
            { "descasca3", new Estado(1, 4, true, 0.9f) }, { "mordida3", new Estado(1, 1, false, 0.9f) },
            { "casca", new Estado(-1, 0, false, 0f) }, { "joga", new Estado(-2, 0, false, 0f) }
        };
        static readonly float[] QuandoPadrao = { 0.70f, 1.45f, 3.30f, 4.05f, 5.90f, 6.65f, 7.90f, 8.62f, 9.50f };
        static readonly string[] OQuePadrao = { "descasca1", "mordida1", "descasca2", "mordida2", "descasca3", "mordida3", "casca", "joga", "inteira" };
        static readonly float[] Risadas = { 2.35f, 4.95f, 8.45f, 9.65f }; // quando ele ri dentro do clipe

        MacacoVisual dono;
        Transform elo0, vazia, ponta;
        readonly Transform[] cascas = new Transform[Gomos], polpas = new Transform[Gomos], marcas = new Transform[Gomos], abas = new Transform[Gomos];
        float[] quando; string[] oQue;
        float tAntes = -1f;
        string estado = "";

        /// <summary>Poe a banana na mao do macaco. Ela so aparece enquanto ele estiver no laco "comeBanana".</summary>
        public static BananaDeComer Criar(MacacoVisual dono)
        {
            if (dono == null || dono.PontoBanana == null) return null;
            var ja = dono.PontoBanana.GetComponentInChildren<BananaDeComer>(true);
            if (ja != null) return ja;
            var modelo = Resources.Load<GameObject>("Jogo/banana-descascada");
            if (modelo == null) return null;

            GameObject go = Instantiate(modelo, dono.PontoBanana);
            go.name = "Banana de comer";
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            VisualRetro.Converter(go);
            // Tinta pura, sem a sombra do corpo dele: com a luz da cena o amarelo da casca virava bege, da cor do pelo.
            // As cores do .glb sao as da previa lidas como "linear"; sem luz saem desbotadas (a casca quase branca),
            // por isso aqui voltam ao tom certo (.linear). Materiais so desta banana: os do modelo ficam como vieram.
            var tintas = new Dictionary<Material, Material>();
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || !ms[i].HasProperty("_SemLuz")) continue;
                    Material nova;
                    if (!tintas.TryGetValue(ms[i], out nova))
                    {
                        nova = new Material(ms[i]) { name = ms[i].name };
                        if (nova.GetFloat("_SemLuz") < 0.5f) nova.SetColor("_BaseColor", nova.GetColor("_BaseColor").linear);
                        nova.SetFloat("_SemLuz", 1f);
                        tintas[ms[i]] = nova;
                    }
                    ms[i] = nova;
                }
                r.sharedMaterials = ms;
            }
            var b = go.AddComponent<BananaDeComer>();
            b.dono = dono;
            b.quando = MacacoVisual.BananaT; b.oQue = MacacoVisual.BananaE;
            if (b.quando == null || b.oQue == null || b.quando.Length != b.oQue.Length || b.quando.Length == 0) { b.quando = QuandoPadrao; b.oQue = OQuePadrao; }
            b.AchaPecas();
            b.Aplica("inteira");
            b.Mostra(false);
            return b;
        }

        void AchaPecas()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.StartsWith("CascaVazia")) { vazia = t; continue; }
                if (n.StartsWith("Ponta")) { ponta = t; continue; }
                int s = n.IndexOf('_');
                if (s <= 0) continue;
                string tipo = n.Substring(0, s);
                int fim = n.IndexOf('_', s + 1);
                int i;
                if (!int.TryParse(fim < 0 ? n.Substring(s + 1) : n.Substring(s + 1, fim - s - 1), out i) || i < 0 || i >= Gomos) continue;
                if (tipo == "Elo") { if (i == 0) elo0 = t; }
                else if (tipo == "Casca") cascas[i] = t;
                else if (tipo == "Polpa") polpas[i] = t;
                else if (tipo == "Mordida") marcas[i] = t;
                else if (tipo == "Abas") abas[i] = t;
            }
        }

        static void Liga(Transform t, bool sim) { if (t != null && t.gameObject.activeSelf != sim) t.gameObject.SetActive(sim); }

        void Mostra(bool sim) { foreach (Transform f in transform) Liga(f, sim); }

        void Aplica(string nome)
        {
            Estado e;
            if (!Estados.TryGetValue(nome, out e)) return;
            estado = nome;
            for (int i = 0; i < Gomos; i++)
            {
                Liga(cascas[i], i < e.casca);
                Liga(polpas[i], i >= e.casca && i < e.polpa);
                Liga(marcas[i], e.marca && i == e.polpa - 1 && e.polpa > e.casca);
                Liga(abas[i], i == e.casca);
            }
            Liga(ponta, e.casca == Gomos);
            Liga(elo0, e.casca >= 0);
            Liga(vazia, e.casca == -1);
            // o punho fecha em volta da banana um pouco acima da base; a cada descascada ela sobe na mao
            if (elo0 != null) elo0.localPosition = new Vector3(0f, -0.8f + e.sobe, 0f);
        }

        string EstadoEm(float t)
        {
            string r = oQue[oQue.Length - 1];
            for (int i = 0; i < quando.Length; i++) if (quando[i] <= t) r = oQue[i];
            return r;
        }

        // tudo o que acontece entre dois instantes do clipe (a, b]
        void Passa(float a, float b)
        {
            for (int i = 0; i < quando.Length; i++) if (quando[i] > a && quando[i] <= b) Evento(oQue[i]);
            for (int i = 0; i < Risadas.Length; i++)
                if (Risadas[i] > a && Risadas[i] <= b)
                {
                    SomRetro.Grito(520f, 640f, 0.07f, 0.26f); SomRetro.Grito(560f, 680f, 0.07f, 0.26f, 0.12f); SomRetro.Grito(600f, 720f, 0.09f, 0.26f, 0.24f);
                }
        }

        void Evento(string nome)
        {
            if (nome == "joga") JogaCasca();
            Aplica(nome);
            if (nome.StartsWith("descasca")) SomRetro.Ruido(0.14f, 0.1f, 2600f, "bandpass");
            else if (nome.StartsWith("mordida")) { SomRetro.Ruido(0.07f, 0.3f, 1200f, "bandpass"); SomRetro.Tom(300f, 0.06f, "square", 0.07f, 180f); }
            else if (nome == "joga") SomRetro.Ruido(0.3f, 0.14f, 800f, "bandpass");
            else if (nome == "inteira") SomRetro.Tom(520f, 0.06f, "sine", 0.08f, 700f);
        }

        // a casca sai da mao voando para o lado, cai no chao e fica la um tempo
        void JogaCasca()
        {
            if (vazia == null || dono == null) return;
            GameObject voa = Instantiate(vazia.gameObject, vazia.position, vazia.rotation);
            voa.name = "Casca jogada fora";
            voa.transform.localScale = vazia.lossyScale;
            voa.SetActive(true);
            Vector3 lado = -dono.transform.right; // a mao que joga e a da esquerda dele na Unity (o modelo vem espelhado)
            StartCoroutine(Voa(voa, lado * 4.6f + Vector3.up * 3.2f - dono.transform.forward * 0.8f));
        }

        IEnumerator Voa(GameObject o, Vector3 vel)
        {
            Vector3 p = o.transform.position;
            while (o != null && p.y > 0.06f)
            {
                vel.y -= 9.5f * Time.deltaTime; p += vel * Time.deltaTime;
                o.transform.position = p;
                o.transform.Rotate(520f * Time.deltaTime, 0f, 300f * Time.deltaTime);
                yield return null;
            }
            if (o == null) yield break;
            p.y = 0.06f; o.transform.position = p; o.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            yield return new WaitForSeconds(5f);
            if (o != null) Destroy(o);
        }

        void LateUpdate()
        {
            if (dono == null) { Destroy(gameObject); return; }
            bool comendo = dono.LacoAtual == Clipe && !dono.EmUmaVez;
            if (!comendo) { if (tAntes >= 0f) Mostra(false); tAntes = -1f; return; }

            float t = dono.TempoDoLaco;
            if (tAntes < 0f) { Mostra(true); Aplica(EstadoEm(t)); }
            else if (t < tAntes) { Passa(tAntes, float.MaxValue); Passa(-1f, t); } // o clipe deu a volta
            else Passa(tAntes, t);
            tAntes = t;

            // a casca vazia fica pendurada na ponta dos dedos, sempre apontando para baixo
            if (estado == "casca" && vazia != null && dono.PontoDedos != null)
            {
                vazia.position = dono.PontoDedos.position;
                vazia.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 6f) * 6f, dono.transform.eulerAngles.y, Mathf.Sin(Time.time * 4.3f) * 8f);
            }
        }
    }
}
