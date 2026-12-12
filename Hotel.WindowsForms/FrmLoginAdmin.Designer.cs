namespace Hotel.WindowsForms;

partial class FrmLoginAdmin
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        lblSubtituloAcceso = new Label();
        lblUsuario = new Label();
        txtUsuario = new TextBox();
        lblContrasena = new Label();
        txtContrasena = new TextBox();
        chkMostrarContrasena = new CheckBox();
        lblError = new Label();
        btnIngresar = new Button();
        btnSalir = new Button();
        SuspendLayout();

        // lblSubtituloAcceso
        lblSubtituloAcceso.AutoSize = false;
        lblSubtituloAcceso.Font = new Font("Georgia", 9.5F, FontStyle.Regular);
        lblSubtituloAcceso.ForeColor = Color.FromArgb(88, 60, 40);
        lblSubtituloAcceso.Location = new Point(36, 18);
        lblSubtituloAcceso.Name = "lblSubtituloAcceso";
        lblSubtituloAcceso.Size = new Size(388, 22);
        lblSubtituloAcceso.TabIndex = 0;
        lblSubtituloAcceso.Text = "Ingrese sus credenciales de administrador para continuar.";

        // lblUsuario
        lblUsuario.AutoSize = false;
        lblUsuario.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        lblUsuario.ForeColor = Color.FromArgb(46, 31, 20);
        lblUsuario.Location = new Point(36, 54);
        lblUsuario.Name = "lblUsuario";
        lblUsuario.Size = new Size(388, 20);
        lblUsuario.TabIndex = 1;
        lblUsuario.Text = "Usuario";

        // txtUsuario
        txtUsuario.BackColor = Color.FromArgb(252, 248, 240);
        txtUsuario.BorderStyle = BorderStyle.FixedSingle;
        txtUsuario.Font = new Font("Segoe UI", 10.5F);
        txtUsuario.ForeColor = Color.FromArgb(42, 29, 20);
        txtUsuario.Location = new Point(36, 78);
        txtUsuario.Name = "txtUsuario";
        txtUsuario.PlaceholderText = "administrador";
        txtUsuario.Size = new Size(388, 28);
        txtUsuario.TabIndex = 2;

        // lblContrasena
        lblContrasena.AutoSize = false;
        lblContrasena.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        lblContrasena.ForeColor = Color.FromArgb(46, 31, 20);
        lblContrasena.Location = new Point(36, 122);
        lblContrasena.Name = "lblContrasena";
        lblContrasena.Size = new Size(388, 20);
        lblContrasena.TabIndex = 3;
        lblContrasena.Text = "Contraseña";

        // txtContrasena
        txtContrasena.BackColor = Color.FromArgb(252, 248, 240);
        txtContrasena.BorderStyle = BorderStyle.FixedSingle;
        txtContrasena.Font = new Font("Segoe UI", 10.5F);
        txtContrasena.ForeColor = Color.FromArgb(42, 29, 20);
        txtContrasena.Location = new Point(36, 146);
        txtContrasena.Name = "txtContrasena";
        txtContrasena.PlaceholderText = "Ingrese su contraseña";
        txtContrasena.Size = new Size(388, 28);
        txtContrasena.TabIndex = 4;
        txtContrasena.UseSystemPasswordChar = true;

        // chkMostrarContrasena
        chkMostrarContrasena.AutoSize = false;
        chkMostrarContrasena.BackColor = Color.Transparent;
        chkMostrarContrasena.Font = new Font("Segoe UI", 9F);
        chkMostrarContrasena.ForeColor = Color.FromArgb(88, 60, 40);
        chkMostrarContrasena.Location = new Point(36, 184);
        chkMostrarContrasena.Name = "chkMostrarContrasena";
        chkMostrarContrasena.Size = new Size(220, 22);
        chkMostrarContrasena.TabIndex = 5;
        chkMostrarContrasena.Text = "Mostrar contraseña";
        chkMostrarContrasena.UseVisualStyleBackColor = false;

        // lblError
        lblError.AutoSize = false;
        lblError.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
        lblError.ForeColor = Color.FromArgb(168, 42, 34);
        lblError.Location = new Point(36, 214);
        lblError.Name = "lblError";
        lblError.Size = new Size(388, 36);
        lblError.TabIndex = 6;
        lblError.Text = string.Empty;

        // btnIngresar
        btnIngresar.BackColor = Color.FromArgb(92, 58, 33);
        btnIngresar.FlatAppearance.BorderColor = Color.FromArgb(196, 154, 69);
        btnIngresar.FlatStyle = FlatStyle.Flat;
        btnIngresar.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        btnIngresar.ForeColor = Color.FromArgb(245, 232, 208);
        btnIngresar.Location = new Point(36, 266);
        btnIngresar.Name = "btnIngresar";
        btnIngresar.Size = new Size(240, 38);
        btnIngresar.TabIndex = 7;
        btnIngresar.Text = "Iniciar Sesión";
        btnIngresar.UseVisualStyleBackColor = false;

        // btnSalir
        btnSalir.BackColor = Color.FromArgb(224, 205, 174);
        btnSalir.DialogResult = DialogResult.Cancel;
        btnSalir.FlatAppearance.BorderColor = Color.FromArgb(140, 92, 52);
        btnSalir.FlatStyle = FlatStyle.Flat;
        btnSalir.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        btnSalir.ForeColor = Color.FromArgb(46, 31, 20);
        btnSalir.Location = new Point(292, 266);
        btnSalir.Name = "btnSalir";
        btnSalir.Size = new Size(132, 38);
        btnSalir.TabIndex = 8;
        btnSalir.Text = "Salir";
        btnSalir.UseVisualStyleBackColor = false;

        // FrmLoginAdmin
        AcceptButton = btnIngresar;
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        CancelButton = btnSalir;
        ClientSize = new Size(460, 328);
        Controls.Add(btnSalir);
        Controls.Add(btnIngresar);
        Controls.Add(lblError);
        Controls.Add(chkMostrarContrasena);
        Controls.Add(txtContrasena);
        Controls.Add(lblContrasena);
        Controls.Add(txtUsuario);
        Controls.Add(lblUsuario);
        Controls.Add(lblSubtituloAcceso);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "FrmLoginAdmin";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Posada del Roble — Inicio de Sesión Administrativo";
        ResumeLayout(false);
        PerformLayout();
    }

    private Label lblSubtituloAcceso;
    private Label lblUsuario;
    private TextBox txtUsuario;
    private Label lblContrasena;
    private TextBox txtContrasena;
    private CheckBox chkMostrarContrasena;
    private Label lblError;
    private Button btnIngresar;
    private Button btnSalir;
}
