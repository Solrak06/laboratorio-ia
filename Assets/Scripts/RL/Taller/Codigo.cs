// Un escenario en una linea de texto, para pasarselo a otra persona: LAB1- y unas 100 letras. Lo que llega de fuera no es de fiar:
// solo son numeros con limites, sin rutas ni identificadores, y todo se revisa al leerlo.
using System;
using System.Collections.Generic;
using System.Text;

namespace LaboratorioIA.RL
{
    public static class Codigo
    {
        const string Marca = "LAB1-"; static readonly char[] Piezas = { Mapa.Suelo, Mapa.Pared, Mapa.Lava, Mapa.Queso, Mapa.ZombiH, Mapa.ZombiV, Mapa.Semaforo };

        public static string De(Mapa m)
        {
            var b = new List<byte> { (byte)m.ancho, (byte)m.alto, (byte)m.inicioX, (byte)m.inicioY, (byte)m.metaX, (byte)m.metaY, (byte)m.quien, (byte)((m.brujula ? 1 : 0) | (m.ojos ? 2 : 0) | (m.olfato ? 4 : 0) | (m.mapa ? 8 : 0)) };
            foreach (var v in new[] { m.llegar, m.acercarse, m.queso, m.peligro, m.prisa }) b.Add((byte)Math.Round(Math.Max(0, Math.Min(1, v)) * 100));
            var n = Encoding.UTF8.GetBytes(Limpio(m.nombre)); b.Add((byte)n.Length); b.AddRange(n);
            int acu = 0, bits = 0; foreach (var c in m.celdas) { acu = acu << 3 | Math.Max(0, Array.IndexOf(Piezas, c)); bits += 3; while (bits >= 8) { bits -= 8; b.Add((byte)(acu >> bits)); acu &= (1 << bits) - 1; } } if (bits > 0) b.Add((byte)(acu << (8 - bits)));
            b.Add(Suma(b, b.Count)); return Marca + Convert.ToBase64String(b.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        /// Busca un codigo dentro de un texto cualquiera (por ejemplo, un mensaje entero). null = no hay ninguno o esta roto.
        public static Mapa Leer(string texto)
        {
            if (string.IsNullOrEmpty(texto) || texto.Length > 20000) return null; int i = texto.IndexOf(Marca, StringComparison.Ordinal); if (i < 0) return null; i += Marca.Length; int j = i; while (j < texto.Length && j - i < 600 && (texto[j] < 128 && char.IsLetterOrDigit(texto[j]) || texto[j] == '-' || texto[j] == '_')) j++;
            try
            {
                var s = texto.Substring(i, j - i).Replace('-', '+').Replace('_', '/'); var b = Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '=')); if (b.Length < 16 || Suma(b, b.Length - 1) != b[b.Length - 1]) return null;
                var m = new Mapa { ancho = b[0], alto = b[1], inicioX = b[2], inicioY = b[3], metaX = b[4], metaY = b[5], quien = (CharacterKind)b[6], brujula = (b[7] & 1) != 0, ojos = (b[7] & 2) != 0, olfato = (b[7] & 4) != 0, mapa = (b[7] & 8) != 0, llegar = b[8] / 100f, acercarse = b[9] / 100f, queso = b[10] / 100f, peligro = b[11] / 100f, prisa = b[12] / 100f };
                int n = b[13], k = 14 + n, total = m.ancho * m.alto; if (m.ancho > Mapa.MaxAncho || m.alto > Mapa.MaxAlto || b.Length != k + (total * 3 + 7) / 8 + 1) return null; m.nombre = Limpio(Encoding.UTF8.GetString(b, 14, n)); if (m.nombre == "") m.nombre = "Escenario";
                var c = new char[total]; int acu = 0, bits = 0; bool luz = false; for (int q = 0; q < total; q++) { if (bits < 3) { acu = acu << 8 | b[k++]; bits += 8; } bits -= 3; int v = acu >> bits & 7; acu &= (1 << bits) - 1; c[q] = v < Piezas.Length ? Piezas[v] : Mapa.Suelo; if (c[q] == Mapa.Semaforo) { if (luz) c[q] = Mapa.Suelo; luz = true; } }
                m.celdas = new string(c); return m.Sanear() ? m : null;
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is IndexOutOfRangeException) { return null; }
        }
        /// Sin etiquetas de formato ni saltos de linea, 40 letras como mucho (y que quepa en un byte de longitud).
        static string Limpio(string s) { var l = new StringBuilder(); foreach (char c in s ?? "") if (c != '<' && c != '>' && !char.IsControl(c) && !char.IsSurrogate(c) && l.Length < 40) l.Append(c); return l.ToString().Trim(); }
        static byte Suma(IReadOnlyList<byte> b, int n) { int s = 7; for (int i = 0; i < n; i++) s = (s * 31 + b[i]) & 0xFFFF; return (byte)(s ^ s >> 8); }
    }
}
