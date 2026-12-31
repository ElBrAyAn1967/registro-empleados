namespace RegistroEmpleados.Dominio;

/// <summary>Por qué no se aceptó un dato. El mensaje dice cómo corregirlo y nunca repite lo que la persona escribió.</summary>
public sealed record ErrorDeCampo(string Campo, string Mensaje);
