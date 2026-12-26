using UnityEngine;

namespace AmongUsVeryBetter;

// Contador de FPS verde no canto de cima, à esquerda
public partial class Hud
{
    private Sprite rotuloFps;
    private readonly SpriteRenderer[] letrasFps = new SpriteRenderer[5]; // "FPS" + até 4 números
    private int quadros, fps;
    private float inicioContagem;

    private void DesenharFps(Camera cam)
    {
        quadros++;
        float passou = Time.unscaledTime - inicioContagem;
        if (passou >= 0.5f)
        {
            fps = Mathf.Min(9999, Mathf.RoundToInt(quadros / passou));
            quadros = 0;
            inicioContagem = Time.unscaledTime;
        }

        if (rotuloFps == null) rotuloFps = Carregar("Fps.png");
        float s = Screen.height / 1080f;
        var verde = new Color(0.1f, 1f, 0.2f, 1f);
        string numero = fps.ToString();

        for (int i = 0; i < letrasFps.Length; i++)
        {
            if (letrasFps[i] == null) letrasFps[i] = Criar("VB_Fps" + i, 30010);
            var r = letrasFps[i];
            r.enabled = i <= numero.Length;
            if (!r.enabled) continue;
            r.color = verde;
            if (i == 0) Colocar(cam, r, rotuloFps, new Rect(8 * s, 4 * s, 60 * s, 30 * s));
            else Colocar(cam, r, numeros[numero[i - 1] - '0'], new Rect((74 + (i - 1) * 16) * s, 4 * s, 17 * s, 30 * s));
        }
    }
}
