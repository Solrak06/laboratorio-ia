// Con el equipo cargado, Windows deja en los nucleos lentos lo que no esta en primer plano, y entrenar pasa de segundos a minutos aunque los rapidos esten libres.
// Mientras hay trabajo de verdad (abrir el programa o entrenar) se pide velocidad normal; en cuanto acaba, se devuelve la decision a Windows para no gastar bateria.
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace LaboratorioIA.Game
{
    public static class Ritmo
    {
        static int puesto = -1;
        public static bool Rapido { get => puesto == 1; set { int v = value ? 1 : 0; if (v == puesto) return; puesto = v; Pedir(value); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void AlAbrir() => Rapido = true;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [StructLayout(LayoutKind.Sequential)] struct Estado { public uint version, control, valor; }
        [DllImport("kernel32")] static extern IntPtr GetCurrentProcess(); [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr h, uint codigo);
        /// Cierra ya. Unity espera a que acaben los calculos en marcha (un intento de la arena), y el proceso se quedaba vivo hasta 40 s sin ventana.
        /// Se llama con todo guardado.
        public static void Cerrar() => TerminateProcess(GetCurrentProcess(), 0);
        [DllImport("kernel32")] static extern bool SetProcessInformation(IntPtr h, int clase, ref Estado e, uint n);
        /// control 1 y valor 0: sin freno. control 0: decide Windows.
        static void Pedir(bool si) { try { var e = new Estado { version = 1, control = si ? 1u : 0u, valor = 0 }; SetProcessInformation(GetCurrentProcess(), 4, ref e, 12); } catch (Exception) { } }   // Windows anteriores al 10 1709 no lo tienen: todo sigue igual
#else
        static void Pedir(bool si) { }
        public static void Cerrar() { }
#endif
    }
}
