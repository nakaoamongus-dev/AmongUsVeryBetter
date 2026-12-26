using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NAudio.Wave;
using Whisper.net;

// Comandos (entrada): "ON <sessão>" e "OFF"
// Respostas (saída):  "TEXTO <sessão> <frase>", "DESLIGADO <sessão>" e "ERRO <motivo>"
const int Taxa = 16000;
const int Quadro = 800;               // 50 ms
const int QuadrosFimDeFrase = 10;     // 0,5 s de pausa: transcreve a frase
const int QuadrosDesligar = 100;      // 5 s sem falar: desliga
const int QuadrosMaximo = 300;        // frase de no máximo 15 s

var saida = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
var trava = new object();
void Enviar(string linha) { lock (saida) saida.WriteLine(linha); }

var fila = new BlockingCollection<(int Sessao, float[] Audio)>();
var (trocas, termos, nomes) = LerPalavras();
var transcritor = Task.Run(Transcrever);

WaveInEvent mic = null;
int sessao = 0, silencio = 0, vozSeguida = 0, quadrosComVoz = 0;
float ruido = 0.004f;
var antes = new Queue<float[]>();     // guarda o começo da palavra
var frase = new List<float>();
bool falando = false;

string comando;
while ((comando = Console.In.ReadLine()) != null)
{
    var p = comando.Split(' ');
    lock (trava)
    {
        if (p[0] == "ON" && p.Length > 1 && int.TryParse(p[1], out int n)) Ligar(n);
        else if (p[0] == "OFF") Desligar();
    }
}
lock (trava) Desligar();              // o jogo fechou

void Ligar(int n)
{
    Desligar();
    sessao = n;
    silencio = vozSeguida = quadrosComVoz = 0;
    falando = false;
    antes.Clear();
    frase.Clear();
    try
    {
        // -1 = microfone padrão do Windows
        var novo = new WaveInEvent { DeviceNumber = -1, WaveFormat = new WaveFormat(Taxa, 16, 1), BufferMilliseconds = 50 };
        novo.DataAvailable += (quem, e) =>
        {
            var audio = new float[e.BytesRecorded / 2];
            for (int i = 0; i < audio.Length; i++) audio[i] = BitConverter.ToInt16(e.Buffer, i * 2) / 32768f;
            lock (trava) if (ReferenceEquals(quem, mic)) Ouvir(audio);
        };
        mic = novo;
        mic.StartRecording();
    }
    catch (Exception e)
    {
        mic = null;
        Enviar("ERRO microfone: " + e.Message.Replace('\n', ' '));
    }
}

void Desligar()
{
    var antigo = mic;
    if (antigo == null) return;
    mic = null;
    Fechar();
    // parar fora da trava: o Windows pode estar esperando o último pedaço de áudio
    Task.Run(() => { antigo.StopRecording(); antigo.Dispose(); });
}

void Ouvir(float[] audio)
{
    float soma = 0;
    foreach (var a in audio) soma += a * a;
    float volume = MathF.Sqrt(soma / Math.Max(1, audio.Length));
    bool voz = volume > Math.Clamp(ruido * 3f, 0.012f, 0.06f);
    ruido = volume < ruido ? volume : ruido + (volume - ruido) * 0.002f;

    vozSeguida = voz ? vozSeguida + 1 : 0;
    if (!falando)
    {
        antes.Enqueue(audio);
        if (antes.Count > 8) antes.Dequeue();
        if (vozSeguida >= 3)          // ignora estalos e cliques
        {
            falando = true;
            frase.AddRange(antes.SelectMany(x => x));
            antes.Clear();
            quadrosComVoz = 3;
            silencio = 0;
            return;
        }
        silencio++;
    }
    else
    {
        frase.AddRange(audio);
        if (voz) { silencio = 0; quadrosComVoz++; }
        else silencio++;
        if (silencio == QuadrosFimDeFrase || frase.Count >= QuadrosMaximo * Quadro) Fechar();
    }

    if (silencio >= QuadrosDesligar)
    {
        Enviar("DESLIGADO " + sessao);
        Desligar();
    }
}

// Manda a frase atual para a transcrição
void Fechar()
{
    if (falando && quadrosComVoz >= 3)  // palavras curtas, como "roxo"
    {
        var audio = frase.ToArray();
        // o Whisper precisa de pelo menos 1 segundo
        if (audio.Length < Taxa * 5 / 4) Array.Resize(ref audio, Taxa * 5 / 4);
        fila.Add((sessao, audio));
    }
    falando = false;
    vozSeguida = 0;
    frase.Clear();
}

async Task Transcrever()
{
    try
    {
        // se você colocar um modelo maior (ggml-small.bin) na pasta, ele é usado
        var modelo = Directory.GetFiles(AppContext.BaseDirectory, "ggml-*.bin")
            .OrderByDescending(f => new FileInfo(f).Length).First();
        using var fabrica = WhisperFactory.FromPath(modelo);
        using var whisper = fabrica.CreateBuilder()
            .WithLanguage("pt")
            // o Whisper só guarda o FIM de um texto longo: o mais importante (os nomes) vai por último
            .WithPrompt("Quem foi? Não fui eu! Funções: impostor, metamorfo, espectro, víbora, tripulante, engenheiro, " +
                "cientista, rastreador, detetive, juiz, barulhento, anjo da guarda. Cores: vermelho, azul, verde, rosa, " +
                "rosado, laranja, amarelo, preto, branco, roxo, marrom, castanho, ciano, lima, bordô, carmim, banana, " +
                "cinzento, bege, coral. " + string.Join(", ", nomes) + ".")
            .WithAudioContextSize(768)   // 15 s em vez de 30: responde bem mais rápido
            .WithNoContext()
            .WithThreads(Math.Clamp(Environment.ProcessorCount / 2, 2, 8))
            .Build();

        // aquecimento: deixa a primeira fala tão rápida quanto as outras
        await foreach (var _ in whisper.ProcessAsync(new float[Taxa * 5 / 4])) { }

        foreach (var (s, audio) in fila.GetConsumingEnumerable())
        {
            var texto = new StringBuilder();
            await foreach (var parte in whisper.ProcessAsync(audio)) texto.Append(parte.Text);
            var limpo = Corrigir(Limpar(texto.ToString()), trocas, termos);
            if (limpo.Length > 0) Enviar($"TEXTO {s} {limpo}");
        }
    }
    catch (Exception e)
    {
        Enviar("ERRO reconhecimento: " + e.Message.Replace('\n', ' '));
        Environment.Exit(1);
    }
}

static string Limpar(string t)
{
    t = Regex.Replace(t, @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*", " ");        // [Música], (risos)
    // frases que o Whisper inventa quando só há barulho
    if (Regex.IsMatch(t, "amara\\.org|legendas? (pela|por)|inscreva-se no canal", RegexOptions.IgnoreCase)) return "";
    if (Regex.IsMatch(t, "(Funções|Cores):")) return "";   // repetiu a lista quando só havia barulho
    // também dá para ditar o sinal em voz alta
    t = Regex.Replace(t, @"[,.]?\s*ponto de exclamação[.!,]?", "!", RegexOptions.IgnoreCase);
    t = Regex.Replace(t, @"[,.]?\s*ponto de interrogação[.?,]?", "?", RegexOptions.IgnoreCase);
    return Regex.Replace(t, @"\s+", " ").Trim();
}

static (List<(Regex, string)>, List<string>, List<string>) LerPalavras()
{
    var trocas = new List<(string Errado, string Certo)>();
    var termos = new List<string>();
    var nomes = new List<string>();
    var arquivo = Path.Combine(AppContext.BaseDirectory, "palavras.txt");
    var secao = "";
    foreach (var bruta in File.Exists(arquivo) ? File.ReadAllLines(arquivo, Encoding.UTF8) : Array.Empty<string>())
    {
        var linha = bruta.Trim();
        if (linha.Length == 0 || linha.StartsWith("#")) continue;
        if (linha.StartsWith("[")) { secao = linha.ToLowerInvariant(); continue; }
        var p = linha.Split('=', 2);
        var certo = p[0].Trim();
        if (certo.Length == 0) continue;
        termos.Add(certo);
        if (secao == "[nomes]") nomes.Add(certo);
        if (certo != certo.ToLowerInvariant()) trocas.Add((certo, certo));   // acerta maiúsculas, como em CriCr
        if (p.Length == 2)
            foreach (var errado in p[1].Split(',', StringSplitOptions.RemoveEmptyEntries))
                if (errado.Trim().Length > 0) trocas.Add((errado.Trim(), certo));
    }
    // expressões maiores primeiro, só palavras inteiras
    var regras = trocas.OrderByDescending(x => x.Errado.Length)
        .Select(x => (new Regex(@"(?<![\p{L}\p{N}-])" + Regex.Escape(x.Errado) + @"(?![\p{L}\p{N}-])",
            RegexOptions.IgnoreCase), x.Certo))
        .ToList();
    return (regras, termos, nomes);
}

static string Corrigir(string texto, List<(Regex, string)> trocas, List<string> termos)
{
    if (texto.Length == 0) return texto;
    foreach (var (errado, certo) in trocas) texto = errado.Replace(texto, certo);

    // uma palavra sozinha que errou só uma letra
    var palavra = texto.Trim('.', ',', '!', '?', ' ');
    if (palavra.Length >= 5 && !palavra.Contains(' ') &&
        !termos.Contains(palavra, StringComparer.OrdinalIgnoreCase))
    {
        var parecidos = termos.Where(t => UmaLetraDeDiferenca(palavra.ToLowerInvariant(), t.ToLowerInvariant())).ToList();
        if (parecidos.Count == 1) texto = texto.Replace(palavra, parecidos[0]);
    }
    return char.ToUpper(texto[0]) + texto.Substring(1);
}

static bool UmaLetraDeDiferenca(string a, string b)
{
    if (Math.Abs(a.Length - b.Length) > 1) return false;
    int i = 0;
    while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
    int ra = a.Length >= b.Length ? 1 : 0, rb = b.Length >= a.Length ? 1 : 0;
    return i + ra <= a.Length && i + rb <= b.Length && a.Substring(i + ra) == b.Substring(i + rb);
}
