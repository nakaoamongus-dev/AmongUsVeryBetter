using System.Collections.Generic;
using BepInEx.Configuration;
using TMPro;
using UnityEngine;
using Obj = UnityEngine.Object;

namespace AmongUsVeryBetter;

// Troca o ciano dos botões (imagem, destaque e texto) e do fundo do menu principal
internal static class CorBotoes
{
    internal static ConfigEntry<bool> Ativo, Inverter;
    internal static ConfigEntry<float> Brilho;
    // alguma mudança ligada: cor escolhida, brilho ou inversão
    internal static bool Ligado => Ativo.Value || Inverter.Value || Brilho.Value < 0.999f;
    internal static ConfigEntry<float> Matiz, Saturacao;

    private class Item
    {
        public GameObject Dono;
        public SpriteRenderer Imagem;
        public TMP_Text Texto;
        public Camera Cam;
        public Color Original, Aplicada;
        public int Versao;
    }

    private static readonly Dictionary<int, Item> itens = new();
    private static readonly HashSet<int> conhecidos = new(); // botões já examinados
    private static readonly List<int> mortos = new();
    private static float proximaBusca, matiz, saturacao, brilho = 1f;
    private static bool ativo, inverter;
    private static int versao = 1, buscas;
    private static string ultimaCena;

    internal static void Configurar(ConfigFile c)
    {
        Ativo = c.Bind("Botoes", "Ativo", false);
        Matiz = c.Bind("Botoes", "Matiz", 0.47f);
        Saturacao = c.Bind("Botoes", "Saturacao", 0.8f);
        Brilho = c.Bind("Botoes", "Brilho", 1f);
        Inverter = c.Bind("Botoes", "Inverter", false);
    }

    internal static Color Cor() => Ajustar(Hsv.ParaRgb(Matiz.Value, Saturacao.Value, 0.92f));

    // inverte claro/escuro mantendo o tom, depois aplica o brilho
    internal static Color Ajustar(Color c)
    {
        if (Inverter.Value)
        {
            float d = 1f - Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            c = new Color(c.r + d, c.g + d, c.b + d, c.a);
        }
        float b = Brilho.Value;
        return new Color(c.r * b, c.g * b, c.b * b, c.a);
    }

    internal static void Aplicar(bool menuPrincipal, bool arrastandoRoda)
    {
        if (Ligado)
        {
            string cena = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (cena != ultimaCena) { ultimaCena = cena; proximaBusca = 0f; conhecidos.Clear(); }

            // procurar é a parte pesada: poucas vezes, e menos ainda durante a partida
            if (Time.unscaledTime >= proximaBusca)
            {
                proximaBusca = Time.unscaledTime + (menuPrincipal ? 0.5f : 1.5f);
                Procurar(menuPrincipal);
            }
        }

        TexturaBotoes.Aplicar(arrastandoRoda);
        // continua mesmo desligado, para devolver as cores quando algo é desativado
        if (Matiz.Value != matiz || Saturacao.Value != saturacao || Brilho.Value != brilho ||
            Ativo.Value != ativo || Inverter.Value != inverter)
        {
            matiz = Matiz.Value; saturacao = Saturacao.Value;
            brilho = Brilho.Value; ativo = Ativo.Value; inverter = Inverter.Value;
            versao++;
        }

        mortos.Clear();
        foreach (var par in itens)
        {
            var i = par.Value;
            if (i.Dono == null) { mortos.Add(par.Key); continue; }
            if (!i.Dono.activeInHierarchy && i.Versao == versao) continue;
            var atual = Ler(i);
            bool jogoTrocou = Diferente(atual, i.Aplicada);
            if (!jogoTrocou && i.Versao == versao) continue; // nada mudou: não faz conta
            if (jogoTrocou) i.Original = atual;
            var nova = Converter(i.Original);
            Gravar(i, nova);
            i.Aplicada = Ler(i);
            i.Versao = versao;
        }
        foreach (var id in mortos) itens.Remove(id);
    }

    private static Color Ler(Item i) =>
        i.Imagem != null ? i.Imagem.color : i.Texto != null ? i.Texto.color : i.Cam.backgroundColor;

    private static void Gravar(Item i, Color c)
    {
        if (i.Imagem != null) i.Imagem.color = c;
        else if (i.Texto != null) i.Texto.color = c;
        else i.Cam.backgroundColor = c;
    }

    private static void Procurar(bool menuPrincipal)
    {
        // de vez em quando reexamina tudo, caso um botão tenha ganhado uma imagem nova
        if (++buscas % 6 == 0) conhecidos.Clear();

        var cam = Camera.main;
        float alto = cam != null ? cam.orthographicSize * 2f : 0f;
        float largo = alto * Screen.width / Screen.height;
        var raizes = new HashSet<int>();

        foreach (var r in Obj.FindObjectsOfType<SpriteRenderer>())
        {
            // fundo do menu: imagens grandes da tela principal
            if (menuPrincipal && alto > 0f && !r.name.StartsWith("VB_"))
            {
                var t = r.bounds.size;
                if (t.x > largo * 0.6f || t.y > alto * 0.6f) Seguir(r); // só no menu principal
            }

            var raiz = r.transform.root;
            if (!raizes.Add(raiz.GetInstanceID())) continue;
            foreach (var botao in raiz.GetComponentsInChildren<PassiveButton>(true)) // inclui os ocultos
            {
                if (!conhecidos.Add(botao.GetInstanceID())) continue;
                foreach (var img in botao.GetComponentsInChildren<SpriteRenderer>(true))
                    if (!img.name.StartsWith("VB_") && SoInterface(img, menuPrincipal)) Seguir(img);
                foreach (var texto in botao.GetComponentsInChildren<TMP_Text>(true))
                    if (SoInterface(texto, menuPrincipal)) Guardar(texto.GetInstanceID(), new Item { Dono = texto.gameObject, Texto = texto });
            }
        }

        if (menuPrincipal && cam != null)
            Guardar(cam.GetInstanceID(), new Item { Dono = cam.gameObject, Cam = cam });
    }

    // Itens dos jogadores, mapa, tarefas e balões nunca são pintados
    private static readonly HashSet<string> Proibidos = new()
    {
        "CosmeticsLayer", "HatParent", "VisorLayer", "SkinLayer", "PetBehaviour", "PlayerControl", "PoolablePlayer",
        "DeadBody", "ColorChip", "NameplateChip", "PlayerVoteArea", "ShipStatus", "LobbyBehaviour", "Minigame",
        "ChatBubble", "ChatNotification"
    };

    private static bool SoInterface(Component alvo, bool menuPrincipal)
    {
        // fora do menu principal, só o que está na camada de interface (o mapa e os bonecos ficam em outras)
        if (!menuPrincipal && alvo.gameObject.layer != 5) return false;
        for (var t = alvo.transform; t != null; t = t.parent)
            foreach (var script in t.GetComponents<MonoBehaviour>())
                for (var tipo = script == null ? null : script.GetIl2CppType(); tipo != null; tipo = tipo.BaseType)
                    if (Proibidos.Contains(tipo.Name)) return false;
        return true;
    }

    private static void Seguir(SpriteRenderer r)
    {
        if (TexturaBotoes.EhBoneco(r)) return;
        TexturaBotoes.Seguir(r);
        Guardar(r.GetInstanceID(), new Item { Dono = r.gameObject, Imagem = r });
    }

    private static void Guardar(int id, Item i)
    {
        if (itens.ContainsKey(id)) return;
        i.Original = i.Aplicada = Ler(i);
        itens[id] = i;
    }

    // As cores dos jogadores (e as sombras delas) nunca mudam
    private static bool CorDeJogador(Color c) => EstaNa(Palette.PlayerColors, c) || EstaNa(Palette.ShadowColors, c);

    private static bool EstaNa(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32> lista, Color c)
    {
        for (int i = 0; i < lista.Length; i++)
        {
            Color p = lista[i];
            if (Mathf.Abs(p.r - c.r) + Mathf.Abs(p.g - c.g) + Mathf.Abs(p.b - c.b) < 0.04f) return true;
        }
        return false;
    }

    private static Color Converter(Color c)
    {
        Hsv.De(c, out float h, out float s, out float v);
        if (h < 0.40f || h > 0.56f || s <= 0.12f || v <= 0.08f || CorDeJogador(c) || !Ligado) return c;
        var nova = Ajustar(Ativo.Value ? Hsv.ParaRgb(Matiz.Value, Saturacao.Value * Mathf.Clamp01(s * 1.25f), v) : c);
        nova.a = c.a;
        return nova;
    }

    private static bool Diferente(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a) > 0.01f;

    internal static void Restaurar()
    {
        Ativo.Value = false;
        Inverter.Value = false;
        Brilho.Value = 1f;
        TexturaBotoes.Restaurar();
        foreach (var i in itens.Values)
            if (i.Dono != null) Gravar(i, i.Original);
        itens.Clear();
        conhecidos.Clear();
        proximaBusca = 0f;
    }
}
