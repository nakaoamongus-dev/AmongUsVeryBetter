using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace AmongUsVeryBetter;

// Pinta o balão de cada mensagem (e o aviso do lobby) com a cor do boneco que aparece nele
internal static class Baloes
{
    internal static ConfigEntry<bool> Ativo;

    private class Item { public SpriteRenderer Fundo, Corpo; public Color Original; public bool Aviso; }
    private static readonly Dictionary<int, Item> itens = new();
    private static float proximaBusca;
    private static bool falhou;

    internal static void Configurar(ConfigFile c) => Ativo = c.Bind("Chat", "CorNosBaloes", false);

    // Pinta no mesmo instante em que o jogo monta o balão, mesmo com o chat fechado
    internal static void Instalar(Harmony harmony)
    {
        Enganchar(harmony, "ChatBubble", nameof(DepoisDoBalao), "SetCosmetics", "SetText", "SetName", "SetLeft", "SetRight");
        Enganchar(harmony, "ChatNotification", nameof(DepoisDoAviso), "SetUp");
    }

    private static void Enganchar(Harmony harmony, string classe, string depois, params string[] metodos)
    {
        var tipo = AccessTools.TypeByName(classe);
        if (tipo == null) { Plugin.Registro.LogWarning($"Classe {classe} não encontrada"); return; }
        foreach (var metodo in AccessTools.GetDeclaredMethods(tipo))
        {
            if (System.Array.IndexOf(metodos, metodo.Name) < 0) continue;
            try
            {
                harmony.Patch(metodo, postfix: new HarmonyMethod(typeof(Baloes), depois));
                Plugin.Registro.LogInfo($"Balões: ligado em {classe}.{metodo.Name}");
            }
            catch (System.Exception e) { Plugin.Registro.LogWarning($"Balões: {classe}.{metodo.Name} falhou: {e.Message}"); }
        }
    }

    private static void DepoisDoBalao(Component __instance) => Montado(__instance, false);
    private static void DepoisDoAviso(Component __instance) => Montado(__instance, true);

    private static void Montado(Component dono, bool aviso)
    {
        if (!Ativo.Value || dono == null) return;
        try
        {
            var i = Registrar(dono.transform, aviso);
            if (i != null) Pintar(i);
        }
        catch (System.Exception e)
        {
            if (!falhou) Plugin.Registro.LogError(e);
            falhou = true;
        }
    }

    private static Item Registrar(Transform balao, bool aviso)
    {
        SpriteRenderer fundo = null, maior = null, corpo = null;
        float maiorArea = 0f;
        foreach (var r in balao.GetComponentsInChildren<SpriteRenderer>(true))
        {
            var m = r.sharedMaterial;
            if (m != null && m.HasProperty("_BodyColor")) { if (corpo == null) corpo = r; continue; }
            if (fundo == null && r.name.ToLowerInvariant().Contains("background")) fundo = r;
            if (r.sprite == null) continue;
            var t = r.drawMode == SpriteDrawMode.Simple ? (Vector2)r.sprite.bounds.size : r.size;
            float area = Mathf.Abs(t.x * r.transform.lossyScale.x * t.y * r.transform.lossyScale.y);
            if (area > maiorArea) { maiorArea = area; maior = r; }
        }
        if (fundo == null && aviso) fundo = maior;
        if (fundo == null || corpo == null) return null;

        int id = fundo.GetInstanceID();
        if (!itens.TryGetValue(id, out var item))
        {
            item = new Item { Fundo = fundo, Corpo = corpo, Original = fundo.color, Aviso = aviso };
            itens[id] = item;
            Plugin.Registro.LogInfo($"Balão: fundo '{fundo.name}' em '{balao.name}'");
        }
        item.Corpo = corpo;
        return item;
    }

    private static void Pintar(Item i)
    {
        var m = i.Corpo.sharedMaterial;
        if (m == null || !m.HasProperty("_BodyColor")) return;
        var cor = m.GetColor("_BodyColor");
        float luz = 0.3f * cor.r + 0.6f * cor.g + 0.1f * cor.b;
        if (i.Aviso)
        {
            // o texto do aviso é claro: cores muito claras escurecem um pouco
            if (luz > 0.6f) cor = Color.Lerp(cor, Color.black, 0.3f);
        }
        // cores muito escuras clareiam um pouco, senão o texto preto some
        else if (luz < 0.4f) cor = Color.Lerp(cor, Color.white, 0.4f - luz);
        cor.a = i.Original.a;
        i.Fundo.color = cor;
    }

    internal static void Alternar()
    {
        Ativo.Value = !Ativo.Value;
        if (Ativo.Value) return;
        foreach (var i in itens.Values)
            if (i.Fundo != null) i.Fundo.color = i.Original;
        itens.Clear();
    }

    internal static void Aplicar()
    {
        if (!Ativo.Value) return;
        if (Time.unscaledTime >= proximaBusca)
        {
            proximaBusca = Time.unscaledTime + 0.15f;
            Procurar();
        }

        // todo quadro, inclusive os escondidos: ao abrir o chat já estão pintados
        foreach (var i in itens.Values)
            if (i.Fundo != null && i.Corpo != null) Pintar(i);
    }

    // Reserva: balões que já existiam antes de ligar a opção
    private static void Procurar()
    {
        foreach (var r in Object.FindObjectsOfType<SpriteRenderer>())
        {
            if (!r.name.ToLowerInvariant().Contains("background") || itens.ContainsKey(r.GetInstanceID())) continue;
            for (var t = r.transform; t != null; t = t.parent)
                if (t.name.ToLowerInvariant().Contains("chatbubble")) { Registrar(t, false); break; }
        }
    }
}
