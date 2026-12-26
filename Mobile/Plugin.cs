using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace AmongUsVeryBetter;

[BepInPlugin("com.verybetter.amongus", "AmongUs Very Better", "0.2.2")]
public class Plugin : BasePlugin
{
    internal static ConfigEntry<float> AjusteX, AjusteY;
    internal static BepInEx.Logging.ManualLogSource Registro;
    internal static ConfigFile Instancia;

    internal static bool Android;

    public override void Load()
    {
        Android = Application.platform == RuntimePlatform.Android;
        Registro = Log;
        Instancia = Config;
        ChatCor.Configurar(Config);
        CorBotoes.Configurar(Config);
        OutrosMods.Configurar(Config);
        Baloes.Configurar(Config);
        Voz.Configurar(Config);
        AjusteX = Config.Bind("Botao", "AjusteX", 0f, "Move o botão do pincel na partida (negativo = esquerda)");
        AjusteY = Config.Bind("Botao", "AjusteY", 0f, "Move o botão do pincel na partida (positivo = baixo)");
        AddComponent<Hud>();
        Baloes.Instalar(new Harmony("com.verybetter.amongus.baloes"));

        // Impede que o clique no nosso menu também aperte botões do jogo atrás dele
        var update = AccessTools.Method(AccessTools.TypeByName("PassiveButtonManager"), "Update");
        if (update != null)
            new Harmony("com.verybetter.amongus").Patch(update,
                prefix: new HarmonyMethod(typeof(Plugin), nameof(PodeClicarNoJogo)));
        else Log.LogWarning("PassiveButtonManager não encontrado: cliques podem atravessar o menu.");
    }

    private static bool PodeClicarNoJogo() => !(Hud.MouseNaHud || (Android && Hud.ToqueNaHud()));
}
