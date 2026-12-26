using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmongUsVeryBetter;

public partial class Hud : MonoBehaviour
{
    public Hud(IntPtr ptr) : base(ptr) { }

    internal static bool MouseNaHud;
    private static Hud instancia;

    internal static bool ToqueNaHud()
    {
        var h = instancia;
        if (h == null || !Input.GetMouseButton(0)) return false;
        return (h.mostrarBotao && !h.chatAberto && h.areaBotao.Contains(Mouse)) || (h.aberto && h.areaMenu.Contains(Mouse));
    }

    // categoria 0 = TUDO (botão laranja do seu desenho)
    private static readonly string[] Nomes = { "Tudo", "Personalização", "Visibilidade", "Chat" };
    // posições em unidades do painel (a moldura do menu tem 1008x705)
    private static readonly Rect Painel = new(0, 0, 1008, 705);
    private static readonly Rect[] Abas =
    {
        new(72, 54, 347, 75), new(442, 52, 76, 79), new(544, 52, 76, 79), new(647, 52, 76, 79)
    };
    private static readonly Rect Fechar = new(-93, 8, 89, 89); // o X, à esquerda da moldura
    private const float SobraX = 93f;                         // quanto a imagem passa da moldura
    private const float Duracao = 0.18f; // segundos para abrir ou fechar
    private float abertura;              // 0 = fechado, 1 = aberto

    private Sprite botao, botaoApertado, personalizar, personalizarAceso;
    private readonly Sprite[] menus = new Sprite[4];
    private SpriteRenderer desenhoBotao, desenhoMenu;
    private SpriteRenderer fundoConta;                 // fundo do botão original do jogo
    private readonly HashSet<int> desespremidos = new();
    private readonly HashSet<int> fundos = new();
    private readonly HashSet<int> registrados = new();
    private AudioSource som;
    private AudioClip somPassar, somClicar;
    private float proximaBuscaSom;
    private bool estavaEmCima;
    private bool aberto, noMenuPrincipal, mostrarBotao;
    private int categoria;
    private Rect areaBotao, areaMenu;
    private float escala, proximaBusca;
    private Collider2D conta;          // botão "A minha conta"

    private static Sprite Carregar(string nome)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome);
        using var m = new MemoryStream();
        s.CopyTo(m);
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, true); // mipmaps: sem serrilhado
        ImageConversion.LoadImage(t, m.ToArray());
        t.hideFlags = HideFlags.HideAndDontSave;
        t.filterMode = FilterMode.Trilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        var sprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        TexturaBotoes.Registrar(nome, t);
        return sprite;
    }

    private void Awake()
    {
        instancia = this;
        botao = Carregar("Botao.png");
        botaoApertado = Carregar("BotaoPressionado.png");
        personalizar = Carregar("Personalizar.png");
        personalizarAceso = Carregar("PersonalizarAceso.png");
        for (int i = 0; i < 4; i++) menus[i] = Carregar($"Menu{i}.png");
        CarregarCores();
        micLigado = Carregar("MicOn.png");
        micDesligado = Carregar("MicOff.png");
    }

    private static Vector2 Mouse => new(Input.mousePosition.x, Screen.height - Input.mousePosition.y);

    private Rect NaTela(Rect r) => new(
        areaMenu.x + (r.x - Painel.x) * escala, areaMenu.y + (r.y - Painel.y) * escala,
        r.width * escala, r.height * escala);

    private void Update()
    {
        string cena = SceneManager.GetActiveScene().name;
        noMenuPrincipal = cena == "MainMenu";
        mostrarBotao = noMenuPrincipal || cena == "OnlineGame" || cena == "Tutorial";

        if (noMenuPrincipal) PosicionarNoMenu();
        else if (mostrarBotao)
        {
            ProcurarCaixa();
            // com o chat aberto o pincel continua no mesmo lugar, só que atrás dele
            chatAberto = caixaChat != null && caixaChat.gameObject.activeInHierarchy;
            if (!chatAberto || areaBotao.width <= 0f) areaBotao = PosicaoNaPartida();
        }
        if (noMenuPrincipal || !mostrarBotao) chatAberto = false;

        float h = Screen.height * 305f / 460f;
        escala = h / Painel.height;
        float w = Painel.width * escala;
        areaMenu = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);

        if (!mostrarBotao || chatAberto || Input.GetKeyDown(KeyCode.Escape)) aberto = false;

        bool noBotao = mostrarBotao && !chatAberto && areaBotao.Contains(Mouse);
        bool noFechar = aberto && NaTela(Fechar).Contains(Mouse);
        MouseNaHud = noBotao || noFechar || (aberto && areaMenu.Contains(Mouse));

        Seguro(ProcurarSons);
        if (AtualizarMicrofone(cena)) { MouseNaHud = true; return; }
        if (noMenuPrincipal && noBotao && !estavaEmCima) Tocar(somPassar);
        estavaEmCima = noBotao;

        Rolar();
        MexerCores();
        if (!Input.GetMouseButtonDown(0)) return;
        if (noBotao) { aberto = !aberto; Tocar(somClicar); return; }
        if (!aberto) return;
        if (noFechar) { aberto = false; Tocar(somClicar); return; }
        if (!areaMenu.Contains(Mouse)) { aberto = false; return; }
        for (int i = 0; i < Abas.Length; i++)
            if (NaTela(Abas[i]).Contains(Mouse)) { categoria = i; Tocar(somClicar); }
    }

    // Encolhe "A minha conta" para a metade esquerda e põe "Personalizar" na direita
    private void PosicionarNoMenu()
    {
        if (conta == null && Time.unscaledTime >= proximaBusca)
        {
            proximaBusca = Time.unscaledTime + 1f;
            foreach (var c in FindObjectsOfType<Collider2D>())
            {
                string n = c.gameObject.name.ToLowerInvariant();
                if (!n.Contains("acountbutton") && !n.Contains("accountbutton")) continue;
                var t = c.transform;
                float largura = c.bounds.size.x;
                var e = t.localScale;
                t.localScale = new Vector3(e.x * 0.49f, e.y, e.z);
                t.position += new Vector3(-largura * 0.255f, 0, 0);
                Physics2D.SyncTransforms();
                conta = c;
                break;
            }
        }

        var cam = Camera.main;
        if (conta != null && cam != null)
        {
            mostrarBotao = conta.gameObject.activeInHierarchy;
            if (!mostrarBotao) return;
            var b = conta.bounds;
            var min = cam.WorldToScreenPoint(b.min);
            var max = cam.WorldToScreenPoint(b.max);
            float largura = max.x - min.x, altura = largura * 70f / 256f;
            float meio = Screen.height - (min.y + max.y) / 2f;
            areaBotao = new Rect(max.x + largura * 0.02f, meio - altura / 2f, largura, altura);
        }
        else // não achou o botão do jogo: mostra no canto de baixo
        {
            float s = Screen.height / 1080f;
            areaBotao = new Rect(20 * s, Screen.height - 90 * s, 327 * s, 73 * s);
        }
    }

    // Usa o desenho e a fonte do próprio jogo, só desfazendo o esmagamento
    private void ArrumarTextoEIcone()
    {
        var botaoJogo = conta.bounds;
        float w = botaoJogo.size.x;
        if (w <= 0) return;

        foreach (var r in conta.GetComponentsInChildren<Renderer>(false))
        {
            var t = r.transform;
            int id = t.GetInstanceID();
            var b = r.bounds;
            if (b.size.x <= 0) continue;

            if (!desespremidos.Contains(id) && (fundos.Contains(id) || b.size.x > w * 0.7f))
            {
                fundos.Add(id);
                var sr = r.TryCast<SpriteRenderer>();
                if (sr != null) fundoConta = sr;
                continue;
            }

            if (desespremidos.Add(id))
            {
                var e = t.localScale;
                t.localScale = new Vector3(e.x / 0.49f, e.y, e.z);
                b = r.bounds;
            }

            bool icone = r.TryCast<SpriteRenderer>() != null;

            // diminui por igual até caber no botão (sem esticar)
            float maximo = w * (icone ? 0.18f : 0.60f);
            float alturaMax = botaoJogo.size.y * 0.80f;
            float k = Mathf.Min(1f, Mathf.Min(maximo / b.size.x, alturaMax / Mathf.Max(b.size.y, 0.001f)));
            if (k < 0.99f)
            {
                var e = t.localScale;
                t.localScale = new Vector3(e.x * k, e.y * k, e.z);
                b = r.bounds;
            }
            float subir = botaoJogo.center.y - b.center.y;
            float mover = icone ? botaoJogo.min.x + w * 0.06f - b.min.x
                                : botaoJogo.max.x - w * 0.07f - b.max.x;
            t.position += new Vector3(mover, subir, 0);

            if (registrados.Add(id)) // ajuda a achar o problema pelo LogOutput.log
                Plugin.Registro.LogInfo($"Minha Conta: '{r.gameObject.name}' pai '{t.parent?.name}' icone={icone} " +
                    $"tamanho={b.size.x:0.00}x{b.size.y:0.00} botao={w:0.00}x{botaoJogo.size.y:0.00}");
        }
    }

    // Pega os mesmos sons que o jogo já usa nos botões
    private void ProcurarSons()
    {
        if ((somPassar != null && somClicar != null) || Time.unscaledTime < proximaBuscaSom) return;
        proximaBuscaSom = Time.unscaledTime + 3f;
        // usa o som do botão "A minha conta", que é do próprio jogo (e não de outro mod)
        var clicar = typeof(PassiveButton).GetProperty("ClickSound");
        var passar = typeof(PassiveButton).GetProperty("HoverSound");
        if (conta != null)
        {
            var dono = conta.GetComponent<PassiveButton>();
            if (dono != null)
            {
                somClicar = clicar?.GetValue(dono) as AudioClip;
                somPassar = passar?.GetValue(dono) as AudioClip;
                Plugin.Registro.LogInfo($"Sons do botão: {somClicar?.name} / {somPassar?.name}");
            }
        }
        // reserva: só aceita os sons padrão do jogo, pelo nome
        foreach (var botao in FindObjectsOfType<PassiveButton>())
        {
            var c = clicar?.GetValue(botao) as AudioClip;
            var p = passar?.GetValue(botao) as AudioClip;
            if (somClicar == null && c != null && c.name.ToLowerInvariant() == "ui_select") somClicar = c;
            if (somPassar == null && p != null && p.name.ToLowerInvariant() == "ui_hover") somPassar = p;
        }
    }

    private void Tocar(AudioClip clip)
    {
        if (clip == null) return;
        if (som == null)
        {
            som = gameObject.AddComponent<AudioSource>();
            som.playOnAwake = false;
        }
        som.clip = clip;
        som.Play();
    }

    // Desenha com sprites, como o próprio jogo, sem usar as funções de GUI do Unity
    private void LateUpdate()
    {

        var cam = Camera.main;
        if (cam == null) return;
        if (desenhoBotao == null) desenhoBotao = Criar("VB_Botao", 30000);
        if (desenhoMenu == null) desenhoMenu = Criar("VB_Menu", 30001);

        if (noMenuPrincipal && mostrarBotao && conta != null) ArrumarTextoEIcone();

        desenhoBotao.enabled = mostrarBotao;
        // ao trocar de cena some na hora; senão anima
        abertura = mostrarBotao ? Mathf.MoveTowards(abertura, aberto ? 1f : 0f, Time.unscaledDeltaTime / Duracao) : 0f;
        desenhoMenu.enabled = abertura > 0f;

        bool aceso = aberto || (!chatAberto && areaBotao.Contains(Mouse));
        if (mostrarBotao)
        {
            var sprite = noMenuPrincipal ? (aceso ? personalizarAceso : personalizar)
                                         : (aceso ? botaoApertado : botao);
            Colocar(cam, desenhoBotao, sprite, areaBotao);
        }


        // Fica na mesma profundidade do botão do jogo, assim o fade da tela cobre os dois
        if (noMenuPrincipal && fundoConta != null)
        {
            desenhoBotao.sortingLayerID = fundoConta.sortingLayerID;
            desenhoBotao.sortingOrder = fundoConta.sortingOrder;
            desenhoBotao.gameObject.layer = fundoConta.gameObject.layer;
            var p = desenhoBotao.transform.position;
            p.z = fundoConta.transform.position.z - 0.05f;
            desenhoBotao.transform.position = p;
            desenhoBotao.color = new Color(1f, 1f, 1f, fundoConta.color.a);
        }
        else if (!noMenuPrincipal && vizinhoDoPincel != null)
        {
            // mesma camada e profundidade dos botões do jogo: o chat passa por cima
            desenhoBotao.sortingLayerID = vizinhoDoPincel.sortingLayerID;
            desenhoBotao.sortingOrder = vizinhoDoPincel.sortingOrder;
            desenhoBotao.gameObject.layer = vizinhoDoPincel.gameObject.layer;
            var p = desenhoBotao.transform.position;
            p.z = vizinhoDoPincel.transform.position.z;
            desenhoBotao.transform.position = p;
            desenhoBotao.color = Color.white;
        }
        else
        {
            desenhoBotao.sortingLayerID = 0;
            desenhoBotao.sortingOrder = 30000;
            desenhoBotao.gameObject.layer = 5;
            desenhoBotao.color = Color.white;
        }

        var area = areaMenu;
        float alfa = 0f;
        if (abertura > 0f)
        {
            // abrir: vem chegando perto da tela; fechar: faz o caminho de volta
            alfa = 1f - (1f - abertura) * (1f - abertura);
            float tamanho = Mathf.Lerp(0.5f, 1f, alfa);
            area = new Rect(areaMenu.center.x - areaMenu.width * tamanho / 2f,
                            areaMenu.center.y - areaMenu.height * tamanho / 2f,
                            areaMenu.width * tamanho, areaMenu.height * tamanho);
            float sobra = SobraX * area.width / Painel.width;
            Colocar(cam, desenhoMenu, menus[categoria], new Rect(area.x - sobra, area.y, area.width + sobra, area.height));
            desenhoMenu.color = new Color(1f, 1f, 1f, alfa);
        }
        DesenharCores(cam, area, alfa);
        DesenharMicrofone(cam);
        DesenharFps(cam);

        // as opções vêm depois do desenho: se uma falhar, o menu continua aparecendo
        OutrosMods.Preparar();
        Seguro(() => CorBotoes.Aplicar(noMenuPrincipal, arrastando == 4 || arrastando == 6)); // antes do chat, para não sobrescrever a cor dele
        ChatCor.Aplicar();
        Baloes.Aplicar();
    }

    private static readonly HashSet<string> falhas = new();

    private static void Seguro(Action acao)
    {
        try { acao(); }
        catch (Exception e)
        {
            if (falhas.Add(e.Message)) Plugin.Registro.LogError(e); // registra uma vez só
        }
    }

    private static SpriteRenderer Criar(string nome, int ordem)
    {
        var o = new GameObject(nome);
        o.layer = 5; // camada de interface
        var r = o.AddComponent<SpriteRenderer>();
        r.sortingOrder = ordem;
        return r;
    }

    private static void Colocar(Camera cam, SpriteRenderer r, Sprite sprite, Rect area)
    {
        r.sprite = sprite;
        float unidade = cam.orthographicSize * 2f / Screen.height; // unidades do jogo por pixel
        var t = r.transform;
        if (t.parent != cam.transform) t.SetParent(cam.transform, false);
        t.localRotation = Quaternion.identity;
        t.localPosition = new Vector3((area.center.x - Screen.width / 2f) * unidade,
                                      (Screen.height / 2f - area.center.y) * unidade, cam.nearClipPlane + 0.5f);
        r.transform.localScale = new Vector3(area.width * unidade * 100f / sprite.rect.width,
                                             area.height * unidade * 100f / sprite.rect.height, 1f);
    }
}
