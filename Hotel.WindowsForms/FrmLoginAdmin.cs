using System.Security.Cryptography;
using System.Text;
using Hotel.WindowsForms.Servicios;

namespace Hotel.WindowsForms;

/// <summary>
/// Pantalla de autenticación previa para acceder a la interfaz administrativa.
/// </summary>
public partial class FrmLoginAdmin : Form
{
    public const int MaxIntentosLogin = 3;
    private const string UsuarioEsperado = "administrador";
    private const string ContrasenaEsperada = "admin123";
    private int _intentosFallidos;

    public int IntentosFallidos => _intentosFallidos;
    public int IntentosRestantes => Math.Max(0, MaxIntentosLogin - _intentosFallidos);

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

    /// <summary>
    /// Registra un intento de acceso respetando el límite máximo de intentos fallidos.
    /// </summary>
    public bool IntentarAcceso(string? usuario, string? contrasena)
    {
        if (_intentosFallidos >= MaxIntentosLogin)
            return false;

        if (ValidarCredenciales(usuario, contrasena))
            return true;

        _intentosFallidos++;
        return false;
    }

    private void BtnIngresar_Click(object? sender, EventArgs e)
    {
        if (IntentarAcceso(txtUsuario.Text, txtContrasena.Text))
        {
            DialogResult = DialogResult.OK;
            Close();
            return;
        }

        if (IntentosRestantes <= 0)
        {
            txtUsuario.Enabled = false;
            txtContrasena.Enabled = false;
            chkMostrarContrasena.Enabled = false;
            btnIngresar.Enabled = false;
            lblError.Text = $"Se alcanzó el límite máximo de {MaxIntentosLogin} intentos fallidos. Acceso bloqueado.";
            MessageBox.Show(
                $"Ha superado el límite máximo de {MaxIntentosLogin} intentos fallidos. La aplicación se cerrará por seguridad.",
                "Acceso bloqueado",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            DialogResult = DialogResult.Cancel;
            Close();
            return;
        }

        lblError.Text = $"Usuario o contraseña incorrectos. Le quedan {IntentosRestantes} intento(s).";
        txtContrasena.Clear();
        txtContrasena.Focus();
    }
}
