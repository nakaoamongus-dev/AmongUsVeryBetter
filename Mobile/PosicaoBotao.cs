using System.Collections.Generic;
using UnityEngine;

namespace AmongUsVeryBetter;

// Na partida o pincel encosta no botão mais à esquerda da fileira de cima,
// seja no lobby, andando pelo mapa ou na reunião
public partial class Hud
{
    private readonly List<Collider2D> botoesDoTopo = new();
    private float proximaBuscaTopo;
    private readonly List<SpriteRenderer> imagensDoTopo = new();
    private SpriteRenderer vizinhoDoPincel; // botão do jogo ao lado: copiamos a profundidade dele
    private bool chatAberto;
    private Vector2 posicaoFirme, candidata;
    private float candidataDesde;
    private bool temPosicao;

    private static bool DaInterface(Transform t)
    {
        var cam = Camera.main;
        return t.gameObject.layer == 5 || (cam != null && t.IsChildOf(cam.transform));
    }

    private Rect PosicaoNaPartida()
    {
        float alto = Screen.height, s = alto / 1080f;
        var area = new Rect(Screen.width - 611 * s, 18 * s, 140 * s, 132 * s); // reserva

        if (Time.unscaledTime >= proximaBuscaTopo)
        {
            proximaBuscaTopo = Time.unscaledTime + 0.6f;
            botoesDoTopo.Clear();
            foreach (var b in FindObjectsOfType<PassiveButton>())
            {
                var c = b.GetComponent<Collider2D>();
                if (c != null && DaInterface(c.transform)) botoesDoTopo.Add(c);
            }
            imagensDoTopo.Clear();
            foreach (var i in FindObjectsOfType<SpriteRenderer>())
                if (!i.name.StartsWith("VB_") && DaInterface(i.transform)) imagensDoTopo.Add(i);
        }

        bool achouVizinho = false;
        var cam = Camera.main;
        if (cam != null)
        {
            var fileira = new List<Rect>();
            foreach (var c in botoesDoTopo)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                var r = NaTelaDe(cam, c.bounds);
                if (r.center.x < Screen.width * 0.5f || r.center.x > Screen.width) continue;
                if (r.center.y < 0f || r.center.y > alto * 0.16f) continue;       // só o topo
                if (r.width < alto * 0.04f || r.width > alto * 0.2f) continue;    // tamanho de botão
                if (r.height < alto * 0.04f || r.height > alto * 0.2f) continue;
                fileira.Add(r);
            }
            fileira.Sort((a, b) => b.xMax.CompareTo(a.xMax));

            // parte do canto direito e segue enquanto os botões estiverem juntos
            float esquerda = Screen.width;
            Rect vizinho = default;
            bool achou = false;
            foreach (var r in fileira)
            {
                float folga = achou ? alto * 0.09f : alto * 0.15f;
                if (r.xMax < esquerda - folga) break;
                if (r.x < esquerda) { esquerda = r.x; vizinho = r; achou = true; }
            }

            if (achou)
            {
                achouVizinho = true;
                // procura a moldura cinza em volta desse botão (sozinha ou a dupla chat + opções)
                float borda = vizinho.center.x - 77f * s;
                SpriteRenderer moldura = null;
                float menor = float.MaxValue;
                foreach (var i in imagensDoTopo)
                {
                    if (i == null || !i.enabled || !i.gameObject.activeInHierarchy) continue;
                    var q = NaTelaDe(cam, i.bounds);
                    if (!q.Contains(vizinho.center)) continue;
                    if (q.width < 90f * s || q.width > 330f * s || q.height < 100f * s || q.height > 175f * s) continue;
                    if (q.x < menor) { menor = q.x; moldura = i; }
                }
                if (moldura != null) { borda = menor; vizinhoDoPincel = moldura; }
                area.x = borda - 15f * s - area.width; // o mesmo espacinho dos botões do jogo
                area.y = vizinho.center.y - area.height / 2f;
            }
        }

        // só muda de lugar se a nova posição se mantiver: evita pulos
        var nova = new Vector2(area.x, area.y);
        if (!achouVizinho) { if (temPosicao) nova = posicaoFirme; area.x = nova.x; area.y = nova.y; }
        else if (!temPosicao || (nova - posicaoFirme).sqrMagnitude < 16f) { posicaoFirme = nova; temPosicao = true; candidata = nova; candidataDesde = Time.unscaledTime; }
        else if ((nova - candidata).sqrMagnitude >= 16f) { candidata = nova; candidataDesde = Time.unscaledTime; }
        else if (Time.unscaledTime - candidataDesde > 0.6f) posicaoFirme = candidata;
        if (achouVizinho) { area.x = posicaoFirme.x; area.y = posicaoFirme.y; }

        area.x = Mathf.Clamp(area.x + Plugin.AjusteX.Value, 0f, Screen.width - area.width);
        area.y = Mathf.Clamp(area.y + Plugin.AjusteY.Value, 0f, alto - area.height);
        return area;
    }
}
