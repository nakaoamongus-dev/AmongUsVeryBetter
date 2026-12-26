using System;
using System.Collections.Generic;
using UnityEngine;
using Obj = UnityEngine.Object;

namespace AmongUsVeryBetter;

// Muitas imagens têm o azul desenhado nelas mesmas (a tinta é branca).
// Fazemos uma cópia e repintamos só os pixels dessa cor.
internal static class TexturaBotoes
{
    private class Copia
    {
        public Sprite Original, Nova;       // nulos nas imagens do próprio mod
        public Texture2D Textura;
        public Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> Tela;
        public int[] Indices;               // só os pixels azuis
        public int[] Tom;                   // qual cor da paleta cada um usa
        public Color32[] Paleta;            // cores originais, sem repetir
        public int Versao;
        public bool EmUso;                  // está aparecendo na tela agora
    }

    private class Rastro { public SpriteRenderer R; public int Ultimo; public Copia C; }
    private static readonly Dictionary<int, Rastro> rastros = new();
    private static readonly List<int> sumidos = new();
    private static readonly System.Diagnostics.Stopwatch relogio = new();

    private static readonly Dictionary<int, Copia> porOriginal = new(); // null = imagem sem azul
    private static readonly Dictionary<int, Copia> porNova = new();
    private static readonly List<Copia> todas = new();
    private static float matiz, saturacao;
    private static bool ligado, falhou, usarCor, inverter;
    private static float brilho = 1f;
    private static int versao = 1;

    private static Copia Montar(Texture2D textura, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> tela,
                                List<int> indices, List<Color32> cores)
    {
        var vistas = new Dictionary<int, int>();
        var paleta = new List<Color32>();
        var tom = new int[cores.Count];
        for (int i = 0; i < cores.Count; i++)
        {
            var p = cores[i];
            int chave = (p.r << 24) | (p.g << 16) | (p.b << 8) | p.a;
            if (!vistas.TryGetValue(chave, out int n)) { n = paleta.Count; vistas[chave] = n; paleta.Add(p); }
            tom[i] = n;
        }
        return new Copia { Textura = textura, Tela = tela, Indices = indices.ToArray(), Tom = tom, Paleta = paleta.ToArray() };
    }

    // Personagens usam um material que troca as cores: não podemos mexer
    internal static bool EhBoneco(SpriteRenderer r)
    {
        var m = r.sharedMaterial;
        return m != null && m.HasProperty("_BodyColor");
    }

    // Imagens do próprio mod (botão Personalizar, menu, títulos)
    internal static void Registrar(string nome, Texture2D t)
    {
        // só as imagens do mod que são botões
        if (!(nome.StartsWith("Personalizar") || nome.StartsWith("Menu") || nome == "BotaoPressionado.png")) return;
        int w = t.width, h = t.height;
        var lidos = t.GetPixels32();
        var indices = new List<int>();
        var cores = new List<Color32>();
        for (int i = 0; i < w * h; i++)
        {
            Color32 p = lidos[i];
            if (!Azul(p)) continue;
            indices.Add(i);
            cores.Add(p);
        }
        if (indices.Count > 0)
            todas.Add(Montar(t, lidos, indices, cores));
    }

    internal static void Seguir(SpriteRenderer r)
    {
        int id = r.GetInstanceID();
        if (!rastros.ContainsKey(id)) rastros[id] = new Rastro { R = r };
    }

    internal static void Aplicar(bool arrastandoRoda)
    {
        relogio.Restart();

        // repintar imagem é pesado: acontece quando você solta a roda
        if (!arrastandoRoda)
        {
            bool novoLigado = CorBotoes.Ligado;
            float m = CorBotoes.Matiz.Value, s = CorBotoes.Saturacao.Value;
            float b = CorBotoes.Brilho.Value;
            bool a = CorBotoes.Ativo.Value, inv = CorBotoes.Inverter.Value;
            if (novoLigado != ligado || (novoLigado && (m != matiz || s != saturacao || b != brilho || a != usarCor || inv != inverter)))
            {
                ligado = novoLigado; matiz = m; saturacao = s; brilho = b; usarCor = a; inverter = inv;
                versao++;
            }
        }

        if (CorBotoes.Ligado)
        {
            sumidos.Clear();
            foreach (var par in rastros)
            {
                var t = par.Value;
                if (t.R == null) { sumidos.Add(par.Key); continue; }
                var atual = t.R.sprite;
                if (atual == null) continue;
                int id = atual.GetInstanceID();
                if (id != t.Ultimo) Trocar(t, atual, id); // só quando o jogo muda a imagem
                if (t.C != null && t.C.Versao != versao && t.R.gameObject.activeInHierarchy) t.C.EmUso = true;
            }
            foreach (var id in sumidos) rastros.Remove(id);
        }

        foreach (var c in todas)
        {
            if (c.Versao == versao) continue;
            // o que está na tela (e o próprio mod) muda na hora; o escondido, nos quadros seguintes
            if (c.EmUso || c.Original == null || relogio.ElapsedMilliseconds < 4) Pintar(c);
            c.EmUso = false;
        }
    }

    private static void Trocar(Rastro t, Sprite atual, int id)
    {
        if (!porNova.TryGetValue(id, out var copia) && !porOriginal.TryGetValue(id, out copia))
        {
            copia = Copiar(atual);
            porOriginal[id] = copia;
            if (copia != null)
            {
                porNova[copia.Nova.GetInstanceID()] = copia;
                todas.Add(copia);
                Pintar(copia);
                Plugin.Registro.LogInfo($"Imagem pintada: '{atual.name}' em '{t.R.name}'");
            }
        }
        t.C = copia;
        if (copia == null) { t.Ultimo = id; return; }
        t.R.sprite = copia.Nova;
        t.Ultimo = copia.Nova.GetInstanceID();
    }

    // Só o verde-água/ciano da interface. Os visores dos personagens são mais azulados e ficam de fora.
    private static bool Azul(Color32 p)
    {
        if (p.a <= 10) return false;
        Hsv.De(p, out float h, out float s, out float v);
        return h > 0.40f && h < 0.525f && s > 0.12f && v > 0.08f;
    }

    // Procura visores (azul claro) nos desenhos e protege a área do boneco em volta de cada um
    private static bool[] Bonecos(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> pixels, int w, int h)
    {
        var protegido = new bool[w * h];
        var visor = new bool[w * h];
        for (int i = 0; i < w * h; i++)
        {
            Color32 p = pixels[i];
            if (p.a <= 200) continue;
            Hsv.De(p, out float m, out float s, out float v);
            visor[i] = m > 0.525f && m < 0.58f && s > 0.18f && s < 0.55f && v > 0.55f;
        }

        var fila = new Stack<int>();
        for (int inicio = 0; inicio < w * h; inicio++)
        {
            if (!visor[inicio]) continue;
            int x0 = w, x1 = 0, y0 = h, y1 = 0, total = 0;
            visor[inicio] = false;
            fila.Push(inicio);
            while (fila.Count > 0)
            {
                int i = fila.Pop(), x = i % w, y = i / w;
                total++;
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                if (x > 0 && visor[i - 1]) { visor[i - 1] = false; fila.Push(i - 1); }
                if (x < w - 1 && visor[i + 1]) { visor[i + 1] = false; fila.Push(i + 1); }
                if (y > 0 && visor[i - w]) { visor[i - w] = false; fila.Push(i - w); }
                if (y < h - 1 && visor[i + w]) { visor[i + w] = false; fila.Push(i + w); }
            }
            if (total < 20) continue; // pontinhos soltos não são visor

            // o corpo vai para os lados, um pouco para cima e bastante para baixo (y cresce para cima)
            int lx = x1 - x0 + 1, ly = y1 - y0 + 1;
            for (int y = Math.Max(0, y0 - ly * 3); y <= Math.Min(h - 1, y1 + ly); y++)
                for (int x = Math.Max(0, x0 - lx); x <= Math.Min(w - 1, x1 + lx); x++)
                    protegido[y * w + x] = true;
        }
        return protegido;
    }

    // Uma área ciano que atravessa quase a imagem toda é a barra do botão, não um boneco: pinta inteira
    private static void LiberarBarras(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> pixels,
                                      bool[] protegido, int w, int h)
    {
        var falta = new bool[w * h];
        for (int i = 0; i < w * h; i++) falta[i] = Azul(pixels[i]);

        var fila = new Stack<int>();
        var area = new List<int>();
        for (int inicio = 0; inicio < w * h; inicio++)
        {
            if (!falta[inicio]) continue;
            int x0 = w, x1 = 0;
            area.Clear();
            falta[inicio] = false;
            fila.Push(inicio);
            while (fila.Count > 0)
            {
                int i = fila.Pop(), x = i % w, y = i / w;
                area.Add(i);
                x0 = Math.Min(x0, x); x1 = Math.Max(x1, x);
                if (x > 0 && falta[i - 1]) { falta[i - 1] = false; fila.Push(i - 1); }
                if (x < w - 1 && falta[i + 1]) { falta[i + 1] = false; fila.Push(i + 1); }
                if (y > 0 && falta[i - w]) { falta[i - w] = false; fila.Push(i - w); }
                if (y < h - 1 && falta[i + w]) { falta[i + w] = false; fila.Push(i + w); }
            }
            if (x1 - x0 + 1 >= w * 0.7f)
                foreach (var i in area) protegido[i] = false;
        }
    }

    // Sprites apertados num atlas dividem o retângulo com os vizinhos: apaga o que está fora do desenho
    private static void Recortar(Sprite sprite, Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> pixels,
                                 int w, int h)
    {
        if (!sprite.packed) return;
        try
        {
            var v = sprite.vertices;
            var tri = sprite.triangles;
            var desvio = sprite.pivot - sprite.textureRectOffset;
            var dentro = new bool[w * h];
            static float Lado(Vector2 a, Vector2 b, Vector2 p) => (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
            for (int k = 0; k + 2 < tri.Length; k += 3)
            {
                Vector2 a = v[tri[k]] * sprite.pixelsPerUnit + desvio;
                Vector2 b = v[tri[k + 1]] * sprite.pixelsPerUnit + desvio;
                Vector2 c = v[tri[k + 2]] * sprite.pixelsPerUnit + desvio;
                int x0 = Math.Max(0, (int)Math.Min(a.x, Math.Min(b.x, c.x)));
                int x1 = Math.Min(w - 1, (int)Math.Max(a.x, Math.Max(b.x, c.x)));
                int y0 = Math.Max(0, (int)Math.Min(a.y, Math.Min(b.y, c.y)));
                int y1 = Math.Min(h - 1, (int)Math.Max(a.y, Math.Max(b.y, c.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float d1 = Lado(a, b, p), d2 = Lado(b, c, p), d3 = Lado(c, a, p);
                        bool negativo = d1 < 0 || d2 < 0 || d3 < 0, positivo = d1 > 0 || d2 > 0 || d3 > 0;
                        if (!(negativo && positivo)) dentro[y * w + x] = true;
                    }
            }
            for (int i = 0; i < w * h; i++)
                if (!dentro[i]) pixels[i] = new Color32(0, 0, 0, 0);
        }
        catch (Exception e) { Plugin.Registro.LogWarning($"Não consegui recortar '{sprite.name}': {e.Message}"); }
    }

    // As imagens do jogo não podem ser lidas direto: desenha numa tela auxiliar e lê de lá
    private static Copia Copiar(Sprite sprite)
    {
        RenderTexture rt = null;
        var antes = RenderTexture.active;
        try
        {
            var tex = sprite.texture;
            var area = sprite.textureRect;
            int w = (int)area.width, h = (int)area.height;
            if (w < 2 || h < 2 || w * h > 4096 * 2048) return null;

            rt = RenderTexture.GetTemporary(tex.width, tex.height, 0);
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var copia = new Texture2D(w, h, TextureFormat.RGBA32, false);
            copia.ReadPixels(new Rect(area.x, area.y, w, h), 0, 0);

            var lidos = copia.GetPixels32();
            Recortar(sprite, lidos, w, h);
            copia.SetPixels32(lidos);
            copia.Apply();
            var protegido = Bonecos(lidos, w, h);
            LiberarBarras(lidos, protegido, w, h);
            var indices = new List<int>();
            var cores = new List<Color32>();
            int visiveis = 0;
            for (int i = 0; i < w * h; i++)
            {
                Color32 p = lidos[i];
                if (p.a > 10) visiveis++;
                if (protegido[i] || !Azul(p)) continue;
                indices.Add(i);
                cores.Add(p);
            }
            if (indices.Count == 0 || indices.Count < visiveis * 0.05f) { Obj.Destroy(copia); return null; }

            var deslocamento = sprite.textureRectOffset;
            var pivo = new Vector2((sprite.pivot.x - deslocamento.x) / w, (sprite.pivot.y - deslocamento.y) / h);
            var nova = Sprite.Create(copia, new Rect(0, 0, w, h), pivo, sprite.pixelsPerUnit, 0u,
                                     SpriteMeshType.FullRect, sprite.border);
            copia.hideFlags = HideFlags.HideAndDontSave;
            copia.wrapMode = TextureWrapMode.Clamp;
            nova.hideFlags = HideFlags.HideAndDontSave;
            nova.name = sprite.name;
            var pronta = Montar(copia, lidos, indices, cores);
            pronta.Original = sprite;
            pronta.Nova = nova;
            return pronta;
        }
        catch (Exception e)
        {
            if (!falhou) Plugin.Registro.LogWarning("Não consegui copiar uma imagem: " + e);
            falhou = true;
            return null;
        }
        finally
        {
            RenderTexture.active = antes;
            if (rt != null) RenderTexture.ReleaseTemporary(rt);
        }
    }

    // Converte só a paleta e espalha o resultado nos pixels: rápido
    private static void Pintar(Copia c)
    {
        c.Versao = versao;
        if (c.Textura == null) return;
        var novas = new Color32[c.Paleta.Length];
        for (int k = 0; k < novas.Length; k++)
        {
            Color32 p = c.Paleta[k];
            if (ligado)
            {
                Hsv.De(p, out _, out float s, out float v);
                Color32 n = CorBotoes.Ajustar(usarCor ? Hsv.ParaRgb(matiz, saturacao * Mathf.Clamp01(s * 1.25f), v) : (Color)p);
                n.a = p.a;
                p = n;
            }
            novas[k] = p;
        }
        for (int i = 0; i < c.Indices.Length; i++) c.Tela[c.Indices[i]] = novas[c.Tom[i]];
        c.Textura.SetPixels32(c.Tela);
        c.Textura.Apply();
    }

    internal static void Restaurar()
    {
        foreach (var t in rastros.Values)
            if (t.R != null && t.R.sprite != null && porNova.TryGetValue(t.R.sprite.GetInstanceID(), out var c) && c.Original != null)
                t.R.sprite = c.Original;
        rastros.Clear();
    }
}
