using System.Text;

namespace HotelBooking.AdminSetup;

/// <summary>
/// Lecture d'un mot de passe au clavier, sans aucun écho (ni caractères ni astérisques).
/// Refuse une entrée redirigée : le mot de passe ne peut venir ni d'un pipe ni d'un fichier.
/// </summary>
internal static class ConsolePasswordReader
{
    public static string Read(string prompt)
    {
        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException("Le mot de passe doit être saisi au clavier : l'entrée standard ne peut pas être redirigée.");
        }

        Console.Write(prompt);
        var buffer = new StringBuilder();
        try
        {
            while (true)
            {
                var key = Console.ReadKey(intercept: true);

                if (key.Key == ConsoleKey.Enter)
                {
                    break;
                }

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (buffer.Length > 0)
                    {
                        buffer.Length--;
                    }

                    continue;
                }

                if (!char.IsControl(key.KeyChar))
                {
                    buffer.Append(key.KeyChar);
                }
            }

            return buffer.ToString();
        }
        finally
        {
            // Efface le contenu du tampon de saisie (la chaîne renvoyée reste gérée par le ramasse-miettes).
            for (var i = 0; i < buffer.Length; i++)
            {
                buffer[i] = '\0';
            }

            buffer.Clear();
            Console.WriteLine();
        }
    }
}
