using System;
using System.Windows.Forms;

namespace ReferansSetiKodla
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new KodlaAkisForm());
        }
    }
}
