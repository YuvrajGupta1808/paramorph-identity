namespace Paramorph.Identity.Models;

/// <summary>A limit on what one visitor may do in a time.</summary>
internal enum VisitorLimit
{
    /// <summary>Every request.</summary>
    AnyRequest,

    /// <summary>Requests that send an email.</summary>
    Email,

    /// <summary>Requests that can make an account.</summary>
    NewAccount,

    /// <summary>Tries to sign in.</summary>
    SignIn,
}
