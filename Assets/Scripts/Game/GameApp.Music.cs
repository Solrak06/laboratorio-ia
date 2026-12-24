// Estado del juego -> pieza e intensidad de la musica (las piezas estan en Mis Juegos/Soundtrack/soundtrack/pieces.py).

namespace LaboratorioIA.Game
{
    public partial class GameApp
    {
        /// Una sola banda sonora tranquila (lab_taller, solo las capas suaves) en todo el juego: no cambia de pieza
        /// ni suena ninguna fanfarria por encima.
        public (string piece, float intensity) MusicTarget() => ("lab_taller", 0.35f);

        /// Fanfarrias en los momentos clave (se enganchan a los eventos reales del juego).
        void HookMusicRun() { }

        void HookMusicArena() { }
    }
}
