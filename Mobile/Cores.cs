using System.Collections.Generic;
using UnityEngine;

namespace AmongUsVeryBetter;

// Opções do menu. Cada seção é uma imagem; os controles usam as posições dentro dela.
public partial class Hud
{
    private int arrastando; // 1 roda do chat, 2 transparência, 3 brilho, 4 roda dos botões, 6 brilho dos botões
    private readonly Sprite[] numeros = new Sprite[11];
    private Sprite bolinha, branco, ligado, desligado, secPers, secVis, secChat;
    private readonly List<SpriteRenderer> pecas = new();
    private int usadas;
    private Rect areaAtual;

    private static readonly Rect Janela = new(30, 156, 900, 516); // área que rola
    private static readonly Rect Trilho = new(945, 160, 14, 500);
    private const float RolagemMaxima = 985f;
    private float rolagem, destino;
    private bool arrastandoDedo;
    private float dedoAnterior;
    private int categoriaAnterior;
    private Sprite cabPers, cabVis, cabChat;
    private readonly Dictionary<int, (Sprite Fonte, Rect Parte, Sprite Sprite)> recortes = new();

    // onde cada seção fica (canto e escala), em pixels da imagem do menu
    private bool TemPers => categoria == 0 || categoria == 1;
    private bool TemVis => categoria == 0 || categoria == 2;
    private bool TemChat => categoria == 0 || categoria == 3;
    private Vector3 PosPers => categoria == 0 ? new Vector3(178, 250 - rolagem, 0.87f) : new Vector3(178, 155, 0.87f);
    private Vector3 PosVis => categoria == 0 ? new Vector3(178, 860 - rolagem, 0.87f) : new Vector3(129, 160, 1f);
    private Vector3 PosChat => categoria == 0 ? new Vector3(178, 1125 - rolagem, 0.87f) : new Vector3(178, 155, 0.87f);

    private Rect Area(Vector3 sec, float x, float y, float w, float h)
    {
        float e = areaAtual.width / Painel.width;
        return new Rect(areaAtual.x + (sec.x + x * sec.z) * e, areaAtual.y + (sec.y + y * sec.z) * e,
                        w * sec.z * e, h * sec.z * e);
    }

    private void CarregarCores()
    {
        bolinha = Carregar("Bolinha.png");
        branco = Carregar("Branco.png");
        ligado = Carregar("Ligado.png");
        desligado = Carregar("Desligado.png");
        secPers = Carregar("SecPers.png");
        secVis = Carregar("SecVis.png");
        secChat = Carregar("SecChat.png");
        cabPers = Carregar("CabPers.png");
        cabVis = Carregar("CabVis.png");
        cabChat = Carregar("CabChat.png");
        for (int i = 0; i < 11; i++) numeros[i] = Carregar($"N{i}.png");
    }

    private bool Clicou(Rect r)
    {
        if (!Input.GetMouseButtonDown(0) || !r.Contains(Mouse)) return false;
        Tocar(somClicar);
        return true;
    }

    private void MexerCores()
    {
        if (!aberto || abertura < 1f || !Input.GetMouseButton(0))
        {
            if (arrastando is (>= 1 and <= 4) or 6) Plugin.Instancia.Save();
            arrastando = 0;
            return;
        }
        areaAtual = areaMenu;
        if (arrastando == 5) { ArrastarBarra(); return; }

        if (Input.GetMouseButtonDown(0))
        {
            if (categoria == 0)
            {
                if (NoMenu(Trilho.x - 12, Trilho.y, Trilho.width + 24, Trilho.height).Contains(Mouse))
                {
                    arrastando = 5; Tocar(somClicar); ArrastarBarra(); return;
                }
                // o que está escondido pela rolagem não pode ser clicado
                if (!NoMenu(Janela.x, Janela.y, Janela.width, Janela.height).Contains(Mouse)) return;
            }
            if (TemPers)
            {
                var s = PosPers;
                var roda = Area(s, 0, 55, 260, 260);
                if (Vector2.Distance(Mouse, roda.center) <= roda.width / 2f) { arrastando = 4; Tocar(somClicar); }
                if (Clicou(Area(s, 310, 170, 280, 55))) CorBotoes.Restaurar();
                if (Area(s, 0, 370, 450, 44).Contains(Mouse)) { arrastando = 6; Tocar(somClicar); }
                if (Clicou(Area(s, 0, 495, 300, 65))) CorBotoes.Inverter.Value = !CorBotoes.Inverter.Value;
            }
            if (TemVis && Clicou(Area(PosVis, 0, 60, 300, 65))) OutrosMods.Alternar();
            if (TemChat)
            {
                var s = PosChat;
                var roda = Area(s, 0, 55, 260, 260);
                if (Vector2.Distance(Mouse, roda.center) <= roda.width / 2f) arrastando = 1;
                else if (Area(s, 310, 100, 440, 34).Contains(Mouse)) arrastando = 2;
                else if (Area(s, 310, 200, 440, 34).Contains(Mouse)) arrastando = 3;
                if (arrastando is >= 1 and <= 3) Tocar(somClicar);
                if (Clicou(Area(s, 470, 255, 280, 55))) ChatCor.Restaurar();
                if (Clicou(Area(s, 0, 395, 300, 65))) Baloes.Alternar();
                if (!Plugin.Android && Clicou(Area(s, 0, 525, 300, 65))) Voz.Alternar();
            }
        }

        if (arrastando == 1 || arrastando == 4)
        {
            var roda = Area(arrastando == 1 ? PosChat : PosPers, 0, 55, 260, 260);
            var d = Mouse - roda.center;
            float matiz = Mathf.Repeat(Mathf.Atan2(-d.y, d.x) / (2f * Mathf.PI), 1f);
            float sat = Mathf.Clamp01(d.magnitude / (roda.width / 2f));
            if (arrastando == 1) { ChatCor.Matiz.Value = matiz; ChatCor.Saturacao.Value = sat; ChatCor.Ativo.Value = true; }
            else { CorBotoes.Matiz.Value = matiz; CorBotoes.Saturacao.Value = sat; CorBotoes.Ativo.Value = true; }
        }
        else if (arrastando == 6)
        {
            var barra = Area(PosPers, 5, 375, 440, 34);
            CorBotoes.Brilho.Value = Mathf.Clamp01((Mouse.x - barra.x) / barra.width);
        }
        else if (arrastando == 2 || arrastando == 3)
        {
            var barra = Area(PosChat, 310, 100, 440, 34);
            float v = Mathf.Clamp01((Mouse.x - barra.x) / barra.width);
            if (arrastando == 2) ChatCor.Transparencia.Value = v; else ChatCor.Brilho.Value = v;
            ChatCor.Ativo.Value = true;
        }
    }

    private void Peca(Camera cam, Sprite sprite, Rect area, int camada, Color cor, bool recortar = true)
    {
        // na aba Tudo, o que sai da janela de rolagem é cortado
        float corteCima = 0f, corteBaixo = 0f;
        if (recortar && categoria == 0)
        {
            var janela = NoMenu(Janela.x, Janela.y, Janela.width, Janela.height);
            float topo = Mathf.Max(area.y, janela.y), fundo = Mathf.Min(area.yMax, janela.yMax);
            if (fundo - topo < 1f) return;
            corteCima = (topo - area.y) / area.height;
            corteBaixo = (area.yMax - fundo) / area.height;
            area = new Rect(area.x, topo, area.width, fundo - topo);
        }

        if (usadas == pecas.Count) pecas.Add(Criar("VB_Peca" + usadas, 30002));
        var p = pecas[usadas];
        if (p == null) pecas[usadas] = p = Criar("VB_Peca" + usadas, 30002); // a cena mudou
        if (corteCima > 0.001f || corteBaixo > 0.001f) sprite = Recorte(usadas, sprite, corteCima, corteBaixo);
        usadas++;
        p.enabled = true;
        p.sortingOrder = 30002 + camada;
        p.color = cor;
        Colocar(cam, p, sprite, area);
    }

    // Cria um pedaço da imagem; cada peça guarda só o último, para não acumular memória
    private Sprite Recorte(int peca, Sprite inteiro, float cima, float baixo)
    {
        var r = inteiro.rect;
        float y = Mathf.Floor(r.height * baixo);
        float h = Mathf.Clamp(Mathf.Round(r.height * (1f - cima - baixo)), 1f, r.height - y);
        var parte = new Rect(r.x, r.y + y, r.width, h);

        if (recortes.TryGetValue(peca, out var antigo))
        {
            if (antigo.Sprite != null && antigo.Fonte == inteiro && antigo.Parte.y == parte.y && antigo.Parte.height == parte.height) return antigo.Sprite;
            if (antigo.Sprite != null) Destroy(antigo.Sprite);
        }
        var novo = Sprite.Create(inteiro.texture, parte, new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
        novo.hideFlags = HideFlags.HideAndDontSave;
        recortes[peca] = (inteiro, parte, novo);
        return novo;
    }

    // Roda do mouse e barra de rolagem da aba Tudo
    private void Rolar()
    {
        if (categoria != categoriaAnterior) { categoriaAnterior = categoria; rolagem = destino = 0f; }
        if (!aberto || categoria != 0) return;
        if (NoMenu(0, 0, Painel.width, Painel.height, areaMenu).Contains(Mouse))
            destino -= Input.mouseScrollDelta.y * 70f;
        if (Plugin.Android)
        {
            if (Input.GetMouseButtonDown(0))
                arrastandoDedo = NoMenu(Janela.x, Janela.y, Janela.width, Janela.height, areaMenu).Contains(Mouse);
            else if (!Input.GetMouseButton(0)) arrastandoDedo = false;
            else if (arrastandoDedo && arrastando == 0) // não rola enquanto mexe na roda ou nas barras
                destino -= (Mouse.y - dedoAnterior) * Painel.height / areaMenu.height;
            dedoAnterior = Mouse.y;
        }
        destino = Mathf.Clamp(destino, 0f, RolagemMaxima);
        rolagem = Mathf.MoveTowards(rolagem, destino, Time.unscaledDeltaTime * (200f + Mathf.Abs(destino - rolagem) * 12f));
    }

    private void ArrastarBarra()
    {
        var trilho = NoMenu(Trilho.x, Trilho.y, Trilho.width, Trilho.height);
        float pegador = trilho.height * Janela.height / (Janela.height + RolagemMaxima);
        float v = Mathf.Clamp01((Mouse.y - trilho.y - pegador / 2f) / (trilho.height - pegador));
        rolagem = destino = v * RolagemMaxima;
    }

    private Rect NoMenu(float x, float y, float w, float h) => NoMenu(x, y, w, h, areaAtual);

    private Rect NoMenu(float x, float y, float w, float h, Rect menu)
    {
        float e = menu.width / Painel.width;
        return new Rect(menu.x + x * e, menu.y + y * e, w * e, h * e);
    }

    private void Marca(Camera cam, Vector3 s, float matiz, float sat, Color cor)
    {
        float a = matiz * 2f * Mathf.PI, d = sat * 130f;
        Peca(cam, bolinha, Area(s, 130 + Mathf.Cos(a) * d - 18, 185 - Mathf.Sin(a) * d - 18, 36, 36), 1, cor);
    }

    private void DesenharCores(Camera cam, Rect area, float alfa)
    {
        usadas = 0;
        areaAtual = area;
        var branca = new Color(1f, 1f, 1f, alfa);

        if (alfa > 0f && categoria == 0)
        {
            Peca(cam, cabPers, Area(new Vector3(178, 165 - rolagem, 0.87f), 0, 0, 750, 90), 0, branca);
            Peca(cam, cabVis, Area(new Vector3(178, 775 - rolagem, 0.87f), 0, 0, 750, 90), 0, branca);
            Peca(cam, cabChat, Area(new Vector3(178, 1040 - rolagem, 0.87f), 0, 0, 750, 90), 0, branca);

            // barra de rolagem
            float pegador = Trilho.height * Janela.height / (Janela.height + RolagemMaxima);
            float y = Trilho.y + (Trilho.height - pegador) * rolagem / RolagemMaxima;
            Peca(cam, branco, NoMenu(Trilho.x, Trilho.y, Trilho.width, Trilho.height), 0, new Color(1f, 1f, 1f, 0.18f * alfa), false);
            Peca(cam, branco, NoMenu(Trilho.x, y, Trilho.width, pegador), 1, branca, false);
        }

        if (alfa > 0f && TemPers)
        {
            var s = PosPers;
            Peca(cam, secPers, Area(s, 0, 0, 750, 570), 0, branca);
            Peca(cam, bolinha, Area(s, 5 + 440 * CorBotoes.Brilho.Value - 20, 372, 40, 40), 1, branca);
            Peca(cam, CorBotoes.Inverter.Value ? ligado : desligado, Area(s, 0, 495, 300, 65), 0, branca);
            Marca(cam, s, CorBotoes.Matiz.Value, CorBotoes.Saturacao.Value, branca);
            var amostra = CorBotoes.Cor(); amostra.a = alfa;
            Peca(cam, branco, Area(s, 310, 90, 130, 55), 0, amostra);
        }
        if (alfa > 0f && TemVis)
        {
            var s = PosVis;
            Peca(cam, secVis, Area(s, 0, 0, 750, 175), 0, branca);
            Peca(cam, OutrosMods.Esconder.Value ? ligado : desligado, Area(s, 0, 60, 300, 65), 0, branca);
        }
        if (alfa > 0f && TemChat)
        {
            var s = PosChat;
            Peca(cam, secChat, Area(s, 0, 0, 750, 600), 0, branca);
            Marca(cam, s, ChatCor.Matiz.Value, ChatCor.Saturacao.Value, branca);
            Peca(cam, bolinha, Area(s, 310 + 440 * ChatCor.Transparencia.Value - 20, 97, 40, 40), 1, branca);
            Peca(cam, bolinha, Area(s, 310 + 440 * ChatCor.Brilho.Value - 20, 197, 40, 40), 1, branca);
            var amostra = ChatCor.Cor(); amostra.a *= alfa;
            Peca(cam, branco, Area(s, 310, 255, 130, 55), 0, amostra);
            string texto = Mathf.RoundToInt(ChatCor.Transparencia.Value * 100f) + "%";
            for (int i = 0; i < texto.Length; i++)
                Peca(cam, numeros[texto[i] == '%' ? 10 : texto[i] - '0'], Area(s, 553 + i * 21, 56, 22, 40), 1, branca);
            Peca(cam, Baloes.Ativo.Value ? ligado : desligado, Area(s, 0, 395, 300, 65), 0, branca);
            Peca(cam, !Plugin.Android && Voz.Ativo.Value ? ligado : desligado, Area(s, 0, 525, 300, 65), 0, branca);
        }

        for (int i = usadas; i < pecas.Count; i++)
            if (pecas[i] != null) pecas[i].enabled = false;
    }
}
