# File Container

![NET](https://img.shields.io/badge/NET-10.0-green.svg)
![License](https://img.shields.io/badge/License-MIT-blue.svg)
![VS2022](https://img.shields.io/badge/Visual%20Studio-2026-white.svg)
![Version](https://img.shields.io/badge/Version-1.0.2026.1-yellow.svg)]

Demo Programm zur Erstellung und Verwendung eines einfachen File Containers. Hier wird die Möglichkeit gezeigt, in einer Datei (als Container) weitere Dateien zu serstellen, zu lesen und auch aufzulisten. Das ganze funktionier ähnlich wie bei dem verschlüsseten Container System **VeraCrypt**.
Wichtig bei diesem Design ist, das der Container intern auf einem Dictionary basiert, welches die Dateinamen als Schlüssel und die Dateiinhalte als Byte-Arrays speichert.\
Das bedeutet auber auch, das die gesamte Container-Datei in den Arbeitsspeicher geladen wird. Daher ist dieses System nur für kleinere Dateien und Container geeignet.
Daher ist aber der Container auch besonders sicher, da keine temporären Dateien auf der Festplatte erstellt werden.

Einsatzbereich wären, kleiner Temporäre Dateien, die z.B. zur Parameterübergabe, oder auch zu temporären Speicherung von Benutzerinformationen genutzt werden.

```csharp
SimpleFileContainer container = new SimpleFileContainer(FilePath);

container.AddFile("hello.txt", Encoding.UTF8.GetBytes("Hallo Welt"));
container.AddFile("info.txt", Encoding.UTF8.GetBytes("Geheimer Text"));

Console.WriteLine("Dateien im Container:");
foreach (var file in container.ListFiles())
{
    Console.WriteLine("- " + file);
}

var content = container.ReadFile("hello.txt");
Console.WriteLine("\nInhalt hello.txt:");
Console.WriteLine(Encoding.UTF8.GetString(content));
```

Die Klasse **SimpleFileContainer** dient als Basis zur Erweiterung und zum experimentieren. Weitere Funktionen wie das Löschen von Dateien, das Aktualisieren von Dateien oder das Verschlüsseln des Containers können hinzugefügt werden.
