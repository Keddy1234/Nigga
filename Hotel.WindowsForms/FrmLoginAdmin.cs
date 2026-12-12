using System.Security.Cryptography;
using System.Text;
using Hotel.WindowsForms.Servicios;

namespace Hotel.WindowsForms;

/// <summary>
/// Pantalla de autenticación previa para acceder a la interfaz administrativa.
/// </summary>
public partial class FrmLoginAdmin : Form
{
    private const string UsuarioEsperado = "administrador";
    private const string ContrasenaEsperada = "admin123";

    public FrmLoginAdmin()
    {
        InitializeComponent();
        TemaAdminRustico.AplicarEsteticaSubFormulario(
            this,
            "Acceso Administrativo",
            "Inicie sesión para administrar Posada del Roble",
            TipoPaisajeAdmin.PrincipalHero);

        chkMostrarContrasena.CheckedChanged += (_, _) =>
            txtContrasena.UseSystemPasswordChar = !chkMostrarContrasena.Checked;

        txtUsuario.TextChanged += (_, _) => lblError.Text = string.Empty;
        txtContrasena.TextChanged += (_, _) => lblError.Text = string.Empty;
        btnIngresar.Click += BtnIngresar_Click;
        Shown += (_, _) => txtUsuario.Focus();
    }

    /// <summary>
    /// Valida usuario (insensible a mayúsculas) y contraseña exacta en tiempo constante.
    /// </summary>
    public static bool ValidarCredenciales(string? usuario, string? contrasena)
    {
        if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrEmpty(contrasena))
            return false;

        if (!string.Equals(usuario.Trim(), UsuarioEsperado, StringComparison.OrdinalIgnoreCase))
            return false;

        byte[] ingresada = Encoding.UTF8.GetBytes(contrasena);
        byte[] esperada = Encoding.UTF8.GetBytes(ContrasenaEsperada);
        return ingresada.Length == esperada.Length
               && CryptographicOperations.FixedTimeEquals(ingresada, esperada);
    }

    private void BtnIngresar_Click(object? sender, EventArgs e)
    {
        if (ValidarCredenciales(txtUsuario.Text, txtContrasena.Text))
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        lblError.Text = "Usuario o contraseña incorrectos. Verifique e intente de nuevo.";
        txtContrasena.Clear();
        txtContrasena.Focus();
    }
}
