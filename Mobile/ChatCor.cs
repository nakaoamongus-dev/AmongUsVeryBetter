using BepInEx.Configuration;
using UnityEngine;

namespace AmongUsVeryBetter;

// Guarda a cor escolhida e pinta o fundo do chat (não os balões de mensagem)
internal static class ChatCor
{
    internal static ConfigEntry<bool> Ativo;
    internal static ConfigEntry<float> Matiz, Saturacao, Brilho, Transparencia;

    private static SpriteRenderer fundo;
    private static Color original;
    private static float proximaBusca;

    internal static void Configurar(ConfigFile c)
    {
        Ativo = c.Bind("Chat", "Ativo", false, "Usar a cor escolhida no fundo do chat");
        Matiz = c.Bind("Chat", "Matiz", 0.5f);
        Saturacao = c.Bind("Chat", "Saturacao", 1f);
        Brilho = c.Bind("Chat", "Brilho", 1f);
        Transparencia = c.Bind("Chat", "Transparencia", 0f, "0 = cor inteira, 1 = invisível");
    }

    internal static Color Cor()
    {
        float h = Matiz.Value * 6f, s = Saturacao.Value, v = Brilho.Value;
        float Canal(float n)
        {
            float k = (n + h) % 6f;
            return v - v * s * Mathf.Clamp01(Mathf.Min(k, 4f - k));
        }
        return new Color(Canal(5f), Canal(3f), Canal(1f), 1f - Transparencia.Value);
    }

    internal static void Aplicar()
    {
        if (!Ativo.Value) return;
        if (fundo == null || !fundo.gameObject.activeInHierarchy) Procurar();
        if (fundo == null) return;
        if (Ativo.Value) fundo.color = Cor();
    }

    internal static void Restaurar()
    {
        Ativo.Value = false;
        if (fundo != null) fundo.color = original;
    }

    // Só acha com o chat aberto: a maior imagem de fundo dentro dele, ignorando balões
    private static void Procurar()
    {
        if (Time.unscaledTime < proximaBusca) return;
        proximaBusca = Time.unscaledTime + 0.25f;

        SpriteRenderer melhor = null;
        float melhorArea = 0f;
        bool melhorEhFundo = false;
        foreach (var r in Object.FindObjectsOfType<SpriteRenderer>())
        {
            bool noChat = false, balao = false;
            for (var t = r.transform; t != null; t = t.parent)
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("bubble")) balao = true;
                if (n.Contains("chatscreen") || n.Contains("chatui") || n.Contains("chatcontroller")) noChat = true;
            }
            if (!noChat || balao) continue;

            bool ehFundo = r.name.ToLowerInvariant().Contains("background");
            float area = r.bounds.size.x * r.bounds.size.y;
            if ((ehFundo && !melhorEhFundo) || (ehFundo == melhorEhFundo && area > melhorArea))
            {
                melhor = r; melhorArea = area; melhorEhFundo = ehFundo;
            }
        }

        // ignora coisas pequenas, como o botão de abrir o chat
        if (melhor == null || melhorArea < 6f || melhor == fundo) return;
        fundo = melhor;
        original = melhor.color;
        Plugin.Registro.LogInfo($"Fundo do chat: '{melhor.name}' pai '{melhor.transform.parent?.name}' area={melhorArea:0.0} cor={original}");
    }
}
