using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace AmongUsVeryBetter;

// Conversa com o VozHelper.exe, que ouve o microfone e transcreve fora do jogo
internal static class Voz
{
    internal static ConfigEntry<bool> Ativo;
    internal static ConfigEntry<float> AjusteX, AjusteY;
    internal static bool Ouvindo;

    private static Process processo;
    private static int sessao;
    private static readonly ConcurrentQueue<string> recebidas = new();

    internal static void Configurar(ConfigFile c)
    {
        Ativo = c.Bind("Chat", "Microfone", false, "Mostra o botão de escrever com o microfone no chat");
        AjusteX = c.Bind("Chat", "MicrofoneAjusteX", 0f, "Move o ícone do microfone em pixels (positivo = direita)");
        AjusteY = c.Bind("Chat", "MicrofoneAjusteY", 0f, "Move o ícone do microfone em pixels (positivo = baixo)");
    }

    internal static void Alternar()
    {
        Ativo.Value = !Ativo.Value;
        if (!Ativo.Value) Encerrar();
    }

    private static float proximaTentativa;

    internal static bool Iniciar()
    {
        if (processo != null && !processo.HasExited) return true;
        if (Time.unscaledTime < proximaTentativa) return false;
        proximaTentativa = Time.unscaledTime + 5f;
        string exe = Path.Combine(Paths.BepInExRootPath, "VozHelper", "VozHelper.exe");
        if (!File.Exists(exe))
        {
            Plugin.Registro.LogError($"Não achei {exe}. Rode o compilar.bat de novo.");
            return false;
        }
        try
        {
            var info = new ProcessStartInfo(exe)
            {
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(exe)
            };
            processo = Process.Start(info);
            processo.OutputDataReceived += (_, e) => { if (e.Data != null) recebidas.Enqueue(e.Data); };
            processo.BeginOutputReadLine();
            return true;
        }
        catch (Exception e)
        {
            Plugin.Registro.LogError("Não consegui abrir o VozHelper: " + e.Message);
            processo = null;
            return false;
        }
    }

    private static void Mandar(string comando)
    {
        try { processo?.StandardInput.WriteLine(comando); processo?.StandardInput.Flush(); }
        catch (Exception e) { Plugin.Registro.LogWarning("VozHelper: " + e.Message); Ouvindo = false; }
    }

    internal static void Clicar()
    {
        if (Ouvindo) { Ouvindo = false; Mandar("OFF"); return; } // o que já foi falado ainda é escrito
        if (!Iniciar()) return;
        Ouvindo = true;
        Mandar("ON " + sessao);
    }

    // O chat fechou: desliga e descarta o que ainda estiver sendo transcrito
    internal static void Cancelar()
    {
        if (Ouvindo) Mandar("OFF");
        Ouvindo = false;
        sessao++;
    }

    internal static void Encerrar()
    {
        Cancelar();
        try { processo?.StandardInput.Close(); } catch (Exception) { }
        processo = null;
    }

    internal static void Ler(TextBoxTMP caixa)
    {
        while (recebidas.TryDequeue(out var linha))
        {
            var p = linha.Split(' ', 3);
            if (p[0] == "ERRO") { Plugin.Registro.LogError("VozHelper: " + linha); Ouvindo = false; continue; }
            if (p.Length < 2 || !int.TryParse(p[1], out int s) || s != sessao) continue;
            if (p[0] == "DESLIGADO") Ouvindo = false;
            else if (p[0] == "TEXTO" && p.Length == 3 && caixa != null) Escrever(caixa, p[2]);
        }
        if (Ouvindo && processo != null && processo.HasExited) Ouvindo = false;
    }

    // Junta com o que já está escrito, respeitando o limite de letras do chat
    private static void Escrever(TextBoxTMP caixa, string fala)
    {
        string atual = (caixa.text ?? "").TrimEnd();
        string novo = atual.Length == 0 ? fala : atual + " " + fala;
        int limite = caixa.characterLimit;
        if (limite > 0 && novo.Length > limite)
        {
            int corte = novo.LastIndexOf(' ', limite);
            novo = novo.Substring(0, corte > 0 ? corte : limite);
            if (Ouvindo) { Ouvindo = false; Mandar("OFF"); }
        }
        caixa.SetText(novo, "");
    }
}

// O ícone no chat
public partial class Hud
{
    private Sprite micLigado, micDesligado;
    private SpriteRenderer desenhoMic;
    private TextBoxTMP caixaChat;
    private SpriteRenderer fundoCaixa;
    private float proximaBuscaCaixa;
    private Rect areaMic;
    private bool mostrarMic;

    // Devolve true se o mouse está em cima do microfone
    private bool AtualizarMicrofone(string cena)
    {
        mostrarMic = false;
        if (Plugin.Android || !Voz.Ativo.Value) return false; // o microfone só existe no PC

        if (cena == "OnlineGame" || cena == "Tutorial") ProcurarCaixa();
        else caixaChat = null;

        bool chatAberto = caixaChat != null && caixaChat.gameObject.activeInHierarchy;
        if (!chatAberto) Voz.Cancelar();
        Voz.Ler(chatAberto ? caixaChat : null);
        if (!chatAberto) return false;

        mostrarMic = true;
        Voz.Iniciar(); // carrega o modelo antes do primeiro clique
        areaMic = PosicaoDoMicrofone();
        bool emCima = areaMic.Contains(Mouse) && !(aberto && areaMenu.Contains(Mouse));
        if (emCima && Input.GetMouseButtonDown(0)) { Voz.Clicar(); Tocar(somClicar); }
        return emCima;
    }

    private void ProcurarCaixa()
    {
        if (caixaChat != null && caixaChat.gameObject.activeInHierarchy) return;
        if (Time.unscaledTime < proximaBuscaCaixa) return;
        proximaBuscaCaixa = Time.unscaledTime + 0.25f;
        caixaChat = null;
        fundoCaixa = null;

        foreach (var c in FindObjectsOfType<TextBoxTMP>())
        {
            for (var t = c.transform; t != null; t = t.parent)
            {
                if (!t.name.ToLowerInvariant().Contains("chat")) continue;
                caixaChat = c;
                break;
            }
            if (caixaChat != null) break;
        }
        if (caixaChat == null) return;

        // o fundo da caixa é a imagem comprida no próprio objeto ou logo acima dele
        var nivel = caixaChat.transform;
        for (int i = 0; i < 3 && nivel != null && fundoCaixa == null; i++, nivel = nivel.parent)
        {
            float maior = 0f;
            foreach (var r in nivel.GetComponentsInChildren<SpriteRenderer>(false))
            {
                var tam = r.bounds.size;
                if (tam.x > tam.y * 4f && tam.x > maior) { maior = tam.x; fundoCaixa = r; }
            }
        }
    }

    private readonly List<SpriteRenderer> botoesChat = new();
    private float proximaBuscaBotoes;

    private static Rect NaTelaDe(Camera cam, Bounds b)
    {
        var min = cam.WorldToScreenPoint(b.min);
        var max = cam.WorldToScreenPoint(b.max);
        return new Rect(min.x, Screen.height - max.y, max.x - min.x, max.y - min.y);
    }

    // Guarda as imagens que podem ser botões: as do chat e as clicáveis da interface
    private void ProcurarBotoes()
    {
        if (Time.unscaledTime < proximaBuscaBotoes) return;
        proximaBuscaBotoes = Time.unscaledTime + 0.25f;
        botoesChat.Clear();
        foreach (var r in FindObjectsOfType<SpriteRenderer>())
        {
            if (r.gameObject.layer != 5 || r.name.StartsWith("VB_")) continue;
            bool botao = r.GetComponentInParent<Collider2D>() != null;
            for (var t = r.transform; t != null && !botao; t = t.parent)
                botao = t.name.ToLowerInvariant().Contains("chat");
            if (botao) botoesChat.Add(r);
        }
    }

    // Fica na coluna dos botões do chat, logo ABAIXO do último, sem cobrir nenhum
    private Rect PosicaoDoMicrofone()
    {
        float w = Screen.height * 0.12f, h = w * 113f / 145f;
        float x = Screen.width * 0.86f, y = Screen.height - h;
        var cam = Camera.main;
        if (fundoCaixa != null && cam != null)
        {
            ProcurarBotoes();
            var caixa = NaTelaDe(cam, fundoCaixa.bounds);

            // o botão mais baixo à direita da caixa de texto
            Rect ultimo = default;
            bool achou = false;
            foreach (var r in botoesChat)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.color.a < 0.1f) continue;
                var a = NaTelaDe(cam, r.bounds);
                float dx = a.center.x - caixa.xMax;
                if (dx <= 0f || dx > caixa.width * 0.2f) continue;          // fora da coluna
                if (a.width < caixa.width * 0.08f || a.width > caixa.width * 0.17f) continue; // não é do tamanho de um botão
                if (a.width < a.height * 0.85f || a.width > a.height * 1.8f) continue;
                if (a.center.y < 0f || a.center.y > Screen.height) continue;
                if (!achou || a.yMax > ultimo.yMax) { ultimo = a; achou = true; }
            }

            if (achou)
            {
                w = ultimo.width;
                h = w * 113f / 145f;
                x = ultimo.center.x - w / 2f;
                y = ultimo.yMax + h * 0.12f;
                float sobra = Screen.height - y;
                if (sobra < h)
                {
                    if (sobra >= h * 0.7f) // cabe um pouco menor
                    {
                        h = sobra;
                        w = h * 145f / 113f;
                        x = ultimo.center.x - w / 2f;
                    }
                    else // sem espaço embaixo: vai para o lado esquerdo do último botão
                    {
                        x = ultimo.x - w * 1.1f;
                        y = ultimo.center.y - h / 2f;
                    }
                }
            }
            else // não achou botões: na altura da caixa de texto
            {
                w = caixa.width * 0.11f;
                h = w * 113f / 145f;
                x = caixa.xMax + caixa.width * 0.088f - w / 2f;
                y = caixa.center.y - h / 2f;
            }
        }
        x = Mathf.Clamp(x + Voz.AjusteX.Value, 0f, Screen.width - w);
        y = Mathf.Clamp(y + Voz.AjusteY.Value, 0f, Screen.height - h);
        return new Rect(x, y, w, h);
    }

    private void DesenharMicrofone(Camera cam)
    {
        if (desenhoMic == null)
        {
            if (!mostrarMic) return;
            desenhoMic = Criar("VB_Microfone", 29999); // abaixo do nosso menu
        }
        desenhoMic.enabled = mostrarMic;
        if (mostrarMic) Colocar(cam, desenhoMic, Voz.Ouvindo ? micLigado : micDesligado, areaMic);
    }

    private void OnDestroy() => Voz.Encerrar();
}
