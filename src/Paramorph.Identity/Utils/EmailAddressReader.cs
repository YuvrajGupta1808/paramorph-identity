using System.Net.Mail;
using System.Text;

namespace Paramorph.Identity.Utils;

/// <summary>Decides which texts count as an email address.</summary>
internal static class EmailAddressReader
{
    // The longest address that mail servers pass on (RFC 5321, section 4.5.3.1.3, without the brackets).
    private const int MaxLength = 254;

    /// <summary>Checks that a text is one plain address and nothing else.</summary>
    /// <param name="text">What the person typed, or what Google or GitHub sent.</param>
    /// <returns>True when it can be stored and written to.</returns>
    internal static bool IsAddress(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Length > MaxLength)
        {
            return false;
        }

        // Identity turns letters such as the long s into S, so two different mailboxes would be one account.
        if (!Ascii.IsValid(text))
        {
            return false;
        }

        return MailAddress.TryCreate(text, out MailAddress? address) && address.Address == text;
    }
}
