//-----------------------------------------------------------------------
// <copyright file="Program.cs" company="Lifeprojects.de">
//     Class: Program
//     Copyright © Lifeprojects.de 2026
// </copyright>
// <Template>
// 	Version 2.0.2025.0, 28.4.2025
// </Template>
//
// <author>Gerhard Ahrens - Lifeprojects.de</author>
// <email>developer@lifeprojects.de</email>
// <date>7.1.2026</date>
//
// <summary>
// Demo Programm zur Verwendung eines einfachen File Containers
// </summary>
//-----------------------------------------------------------------------

namespace SimpleFileContainer
{
    /* Imports from NET Framework */
    using System;
    using System.Text;

    using SimpleFileContainer.Core;

    public class Program
    {
        private const string CONTAINERFILE = "demo.sfc";
        private static string currentDirectory = AppDomain.CurrentDomain.BaseDirectory;

        private static void Main(string[] args)
        {
            FilePath = Path.Combine(new DirectoryInfo(currentDirectory).Parent.Parent.Parent.FullName, "DemoDaten", CONTAINERFILE);

            if (Directory.Exists(Path.GetDirectoryName(FilePath)) == false)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            }



            ConsoleMenu.Add("1", "Demo File Container", () => MenuPoint1());
            ConsoleMenu.Add("X", "Beenden", () => ApplicationExit());

            do
            {
                _ = ConsoleMenu.SelectKey(2, 2);
            }
            while (true);
        }

        public static string FilePath { get; set; }

        private static void ApplicationExit()
        {
            Environment.Exit(0);
        }

        private static void MenuPoint1()
        {
            Console.Clear();

            SecureIndexedContainer container = new SecureIndexedContainer(FilePath,"Test.2026");

            /*
            container.AddFile("docs/readme.txt", Encoding.UTF8.GetBytes("Hallo aus dem Container!"));

            container.AddFile("images/logo.txt", Encoding.UTF8.GetBytes("FAKE-IMAGE-DATA"));

            container.AddFile("backup/2026/config.json", Encoding.UTF8.GetBytes("{ \"version\": 1 }"));

            Console.WriteLine("Dateien hinzugefügt.");
            */

            // ============================
            // Ordner auflisten
            // ============================

            Console.WriteLine("\nInhalt von 'docs':");
            foreach (var item in container.ListDirectory("docs"))
            {

            }

            Console.WriteLine("\nInhalt von 'backup':");
            foreach (var item in container.ListDirectory("backup"))
            {
                Console.WriteLine(" - " + item);
            }

            // ============================
            // Alles auflisten
            // ============================
            Console.WriteLine("\nInhalt ListAllFiles':");
            foreach (var item in container.ListAllFiles())
            {
                Console.WriteLine(" - " + item);
            }

            Console.WriteLine("\nInhalt ListAllDirectories':");
            foreach (var item in container.ListAllDirectories())
            {
                Console.WriteLine(" - " + item);
            }

            var findFiles = container.FindFiles("*.txt");

            var smallJson = container.FindFiles(new FileQuery
            {
                Pattern = "*.json",
                MaxSize = 10
            });

            // ============================
            // Datei lesen
            // ============================

            //byte[] data = container.ReadFile("docs/readme.txt");
            //Console.WriteLine("\nGelesener Inhalt:");
            //Console.WriteLine(Encoding.UTF8.GetString(data));

            // ============================
            // Datei umbenennen
            // ============================

            //container.RenameFile("docs/readme.txt", "docs/info.txt");

            //Console.WriteLine("\nDatei umbenannt.");

            // ============================
            // Datei löschen
            // ============================

            //container.DeleteFile("images/logo.txt");
            //Console.WriteLine("Datei gelöscht.");

            // ============================
            // Repack / Compact
            // ============================

            container.Compact();
            Console.WriteLine("\nContainer kompaktisiert.");

            // ============================
            // Endzustand anzeigen
            // ============================

            Console.WriteLine("\nInhalt von 'docs' nach Compact:");
            foreach (var item in container.ListDirectory("docs"))
            {
                Console.WriteLine(" - " + item);
            }

            Console.WriteLine("\nFertig.");
            ConsoleMenu.Wait();
        }
    }
}
