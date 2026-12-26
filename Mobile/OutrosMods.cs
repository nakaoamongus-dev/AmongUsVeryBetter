using System;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AmongUsVeryBetter;

// Esconde a interface (OnGUI) dos outros plugins; o resto deles continua rodando
internal static class OutrosMods
{
    internal static ConfigEntry<bool> Esconder;
    private static bool preparado;

    internal static void Configurar(ConfigFile c) =>
        Esconder = c.Bind("Visibilidade", "EsconderHudDosOutros", false);

    internal static void Alternar()
    {
        Esconder.Value = !Esconder.Value;
        Preparar();
    }

    // Chamado só depois que todos os plugins já foram carregados
    internal static void Preparar()
    {
        if (preparado || !Esconder.Value) return;
        preparado = true;

        var harmony = new Harmony("com.verybetter.amongus.visibilidade");
        var antes = new HarmonyMethod(typeof(OutrosMods), nameof(PodeDesenhar));
        var nosso = typeof(OutrosMods).Assembly;

        foreach (var plugin in IL2CPPChainloader.Instance.Plugins.Values)
        {
            var assembly = plugin.Instance?.GetType().Assembly;
            if (assembly == null || assembly == nosso) continue;

            Type[] tipos;
            try { tipos = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { tipos = e.Types.Where(t => t != null).ToArray(); }

            int achados = 0;
            foreach (var tipo in tipos)
            {
                try
                {
                    var gui = tipo.GetMethod("OnGUI", BindingFlags.Instance | BindingFlags.Public |
                        BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (gui == null) continue;
                    harmony.Patch(gui, prefix: antes);
                    achados++;
                }
                catch (Exception e) { Plugin.Registro.LogWarning($"{tipo.FullName}: {e.Message}"); }
            }
            Plugin.Registro.LogInfo($"Mod '{plugin.Metadata.Name}': {achados} interface(s) controlada(s)");
        }
    }

    private static bool PodeDesenhar() => !Esconder.Value;
}
