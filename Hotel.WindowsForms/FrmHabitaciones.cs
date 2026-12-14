using Hotel.Dominio.Entidades;
using Hotel.Dominio.Enums;
using Hotel.WindowsForms.Servicios;

namespace Hotel.WindowsForms
{
    public partial class FrmHabitaciones : Form
    {
        private int? _idSeleccionado;
        private List<TipoHabitacion> _tipos = new();
        private List<Habitacion> _habitaciones = new();
        private List<Reservacion> _reservaciones = new();
        private readonly ToolTip _tipMapa = new();

        public FrmHabitaciones()
        {
            InitializeComponent();
            TemaAdminRustico.AplicarEsteticaSubFormulario(
                this,
                "Gestión y Mapa de Habitaciones",
                "Disponibilidad por pisos, estados operativos y mantenimiento",
                TipoPaisajeAdmin.TerrazaModulos);
            ConfigurarEventos();
        }

        private void ConfigurarEventos()
        {
            dtpDesde.Value = DateTime.Today;
            dtpHasta.Value = DateTime.Today.AddDays(3);

            txtNumero.MaxLength = 8;
            txtNumero.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    e.Handled = true;
            };
            txtNumero.TextChanged += (s, e) =>
            {
                string limpio = new string(txtNumero.Text.Where(char.IsDigit).Take(8).ToArray());
                if (txtNumero.Text != limpio)
                {
                    int pos = Math.Min(txtNumero.SelectionStart, limpio.Length);
                    txtNumero.Text = limpio;
                    txtNumero.SelectionStart = pos;
                }
            };

            Load += async (s, e) => await CargarTodoAsync();
            btnConsultarMapa.Click += async (s, e) => await RenderizarMapaAsync();
            dtpDesde.ValueChanged += async (s, e) => await RenderizarMapaAsync();
            dtpHasta.ValueChanged += async (s, e) => await RenderizarMapaAsync();
            cmbTipo.SelectedIndexChanged += (_, _) => ActualizarEtiquetaLimiteTipo();
            btnNuevo.Click += (s, e) => Limpiar();
            btnGuardar.Click += async (s, e) => await GuardarAsync();
            btnModificar.Click += async (s, e) => await ModificarAsync();
            btnDesactivar.Click += async (s, e) => await DesactivarAsync();
            dgvHabitaciones.SelectionChanged += (s, e) => SeleccionarFila();
            FormClosed += (_, _) => _tipMapa.Dispose();
        }

        private async Task CargarTodoAsync()
        {
            try
            {
                _tipos = await ApiClient.GetAsync<List<TipoHabitacion>>("api/tiposhabitacion") ?? new();
                _habitaciones = await ApiClient.GetAsync<List<Habitacion>>("api/habitaciones") ?? new();
                _reservaciones = await ApiClient.GetAsync<List<Reservacion>>("api/reservaciones") ?? new();
            }
            catch
            {
                _tipos = CatalogoLocal.Tipos;
                _habitaciones = CatalogoLocal.Habitaciones;
                _reservaciones = ApiClient.ReservacionesLocales;
            }

            if (TemaAdminRustico.EstaCerradoODispuesto(this, cmbTipo, dgvHabitaciones, flpMapa)) return;

            cmbTipo.DataSource = null;
            cmbTipo.DataSource = _tipos;
            cmbTipo.DisplayMember = "Nombre";
            cmbTipo.ValueMember = "Id";
            if (cmbEstado.SelectedIndex < 0) cmbEstado.SelectedIndex = 0;

            ActualizarEtiquetaLimiteTipo();
            RefrescarTabla();
            await RenderizarMapaAsync();
        }

        private int ObtenerCapacidadTipo(int tipoId)
        {
            var tipo = _tipos.FirstOrDefault(t => t.Id == tipoId);
            return tipo != null ? Math.Max(1, tipo.CapacidadTotal) : CatalogoLocal.CapacidadTipo(tipoId);
        }

        private void ActualizarEtiquetaLimiteTipo()
        {
            if (TemaAdminRustico.EstaCerradoODispuesto(this, lblCapacidadTipo, cmbTipo)) return;

            int cap = 2;
            if (cmbTipo.SelectedItem is TipoHabitacion seleccionado)
                cap = Math.Max(1, seleccionado.CapacidadTotal);
            else if (cmbTipo.SelectedValue is int tipoId)
                cap = ObtenerCapacidadTipo(tipoId);

            lblCapacidadTipo.Text = $"Límite: Máx. {cap} pers./hab.";
        }

        /// <summary>
        /// Calcula el estado efectivo de una habitación dentro del rango [desde, hasta) para la matriz visual.
        /// </summary>
        public static EstadoHabitacion CalcularEstadoEnRango(
            Habitacion hab,
            IEnumerable<Reservacion> reservaciones,
            DateTime desde,
            DateTime hasta,
            out Reservacion? reservaSolapada)
        {
            reservaSolapada = null;
            if (hab.FueraDeServicio)
                return hab.EstadoOperativo;

            DateTime ini = desde.Date;
            DateTime fin = hasta.Date > ini ? hasta.Date : ini.AddDays(1);

            var activas = reservaciones
                .Where(r => r.ObtenerHabitacionIds().Contains(hab.Id)
                         && r.Estado is EstadoReservacion.PendientePago or EstadoReservacion.Confirmada or EstadoReservacion.EnCurso
                         && ini < r.FechaFin.Date
                         && fin > r.FechaInicio.Date)
                .OrderByDescending(r => r.Estado == EstadoReservacion.EnCurso ? 1 : 0)
                .ThenBy(r => r.FechaInicio)
                .ToList();

            reservaSolapada = activas.FirstOrDefault();
            if (reservaSolapada != null)
            {
                return reservaSolapada.Estado == EstadoReservacion.EnCurso
                    ? EstadoHabitacion.Ocupada
                    : EstadoHabitacion.Reservada;
            }

            if (hab.EstadoOperativo == EstadoHabitacion.EnLimpieza && ini <= DateTime.Today)
                return EstadoHabitacion.EnLimpieza;

            return EstadoHabitacion.Disponible;
        }

        private async Task RenderizarMapaAsync()
        {
            if (TemaAdminRustico.EstaCerradoODispuesto(this, flpMapa, dtpDesde, dtpHasta)) return;

            DateTime desde = dtpDesde.Value.Date;
            DateTime hasta = dtpHasta.Value.Date;
            if (hasta <= desde)
            {
                hasta = desde.AddDays(1);
                dtpHasta.Value = hasta;
            }

            try
            {
                _reservaciones = await ApiClient.GetAsync<List<Reservacion>>(
                    $"api/reservaciones?Desde={desde:yyyy-MM-dd}&Hasta={hasta:yyyy-MM-dd}") ?? _reservaciones;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                _reservaciones = ApiClient.ReservacionesLocales;
            }
            catch
            {
            }

            if (TemaAdminRustico.EstaCerradoODispuesto(this, flpMapa)) return;

            flpMapa.SuspendLayout();
            flpMapa.Controls.Clear();
            foreach (var h in _habitaciones.OrderBy(x => x.Piso).ThenBy(x => x.Numero))
            {
                string nombreTipo = h.TipoHabitacion?.Nombre
                    ?? _tipos.FirstOrDefault(t => t.Id == h.TipoHabitacionId)?.Nombre
                    ?? "";
                int capTipo = h.TipoHabitacion != null
                    ? Math.Max(1, h.TipoHabitacion.CapacidadTotal)
                    : ObtenerCapacidadTipo(h.TipoHabitacionId);

                var estadoRango = CalcularEstadoEnRango(h, _reservaciones, desde, hasta, out var resSolapada);
                string detalleLinea = resSolapada != null
                    ? $"[{estadoRango} {resSolapada.FechaInicio:dd/MM}-{resSolapada.FechaFin:dd/MM}]"
                    : $"[{estadoRango}]";

                var btn = new Button
                {
                    Width = 158,
                    Height = 102,
                    Margin = new Padding(8),
                    FlatStyle = FlatStyle.Flat,
                    ForeColor = Color.FromArgb(245, 232, 208),
                    BackColor = ObtenerColorEstado(estadoRango),
                    Font = new Font("Georgia", 8.4F, FontStyle.Bold),
                    Text = $"Hab. {h.Numero} (Piso {h.Piso})\n{nombreTipo} · Máx. {capTipo}\n{detalleLinea}",
                    Tag = h
                };
                btn.FlatAppearance.BorderColor = Color.FromArgb(46, 31, 20);
                btn.Click += (s, e) =>
                {
                    tabHabitaciones.SelectedTab = tabMantenimiento;
                    CargarEnFormulario(h);
                };

                var sbDias = new System.Text.StringBuilder();
                sbDias.AppendLine($"Hab. {h.Numero} — {nombreTipo} ({desde:dd/MM} al {hasta:dd/MM})");
                int diasMostrar = Math.Min(10, Math.Max(1, (hasta - desde).Days));
                for (int d = 0; d < diasMostrar; d++)
                {
                    var dia = desde.AddDays(d);
                    var estDia = CalcularEstadoEnRango(h, _reservaciones, dia, dia.AddDays(1), out var rDia);
                    string infoDia = rDia != null ? $"{estDia} ({rDia.Codigo})" : estDia.ToString();
                    sbDias.AppendLine($"• {dia:dd/MM/yyyy}: {infoDia}");
                }
                _tipMapa.SetToolTip(btn, sbDias.ToString().TrimEnd());

                flpMapa.Controls.Add(btn);
            }
            flpMapa.ResumeLayout(true);
        }

        private static Color ObtenerColorEstado(EstadoHabitacion estado) => estado switch
        {
            EstadoHabitacion.Disponible => Color.FromArgb(58, 125, 68),
            EstadoHabitacion.Ocupada => Color.FromArgb(168, 50, 40),
            EstadoHabitacion.EnLimpieza => Color.FromArgb(204, 154, 43),
            EstadoHabitacion.Reservada => Color.FromArgb(52, 101, 148),
            _ => Color.FromArgb(115, 110, 102)
        };

        private void RefrescarTabla()
        {
            if (TemaAdminRustico.EstaCerradoODispuesto(this, dgvHabitaciones)) return;

            dgvHabitaciones.Rows.Clear();
            foreach (var h in _habitaciones)
            {
                string tipo = h.TipoHabitacion?.Nombre
                    ?? _tipos.FirstOrDefault(t => t.Id == h.TipoHabitacionId)?.Nombre
                    ?? h.TipoHabitacionId.ToString();
                int cap = h.TipoHabitacion != null
                    ? Math.Max(1, h.TipoHabitacion.CapacidadTotal)
                    : ObtenerCapacidadTipo(h.TipoHabitacionId);

                dgvHabitaciones.Rows.Add(
                    h.Id,
                    h.Numero,
                    h.Piso,
                    tipo,
                    $"Máx. {cap} pers.",
                    h.EstadoOperativo.ToString(),
                    h.TieneJacuzzi ? "Sí" : "No",
                    h.TieneVistaMar ? "Sí" : "No");
            }
        }

        private void SeleccionarFila()
        {
            if (dgvHabitaciones.CurrentRow == null || dgvHabitaciones.CurrentRow.Index < 0) return;
            int id = Convert.ToInt32(dgvHabitaciones.CurrentRow.Cells[0].Value);
            var hab = _habitaciones.FirstOrDefault(x => x.Id == id);
            if (hab != null) CargarEnFormulario(hab);
        }

        private void CargarEnFormulario(Habitacion hab)
        {
            _idSeleccionado = hab.Id;
            txtNumero.Text = hab.Numero;
            nudPiso.Value = Math.Max(1, hab.Piso);
            cmbTipo.SelectedValue = hab.TipoHabitacionId;
            cmbEstado.SelectedItem = hab.EstadoOperativo.ToString();
            chkJacuzzi.Checked = hab.TieneJacuzzi;
            chkVistaMar.Checked = hab.TieneVistaMar;
        }

        private void Limpiar()
        {
            _idSeleccionado = null;
            txtNumero.Clear();
            nudPiso.Value = 1;
            if (cmbTipo.Items.Count > 0) cmbTipo.SelectedIndex = 0;
            cmbEstado.SelectedIndex = 0;
            chkJacuzzi.Checked = false;
            chkVistaMar.Checked = false;
            txtNumero.Focus();
        }

        private Habitacion LeerFormulario()
        {
            Enum.TryParse<EstadoHabitacion>(cmbEstado.SelectedItem?.ToString(), out var estado);
            int tipoId = cmbTipo.SelectedValue is int id ? id : (_tipos.FirstOrDefault()?.Id ?? 1);
            return new Habitacion
            {
                Id = _idSeleccionado ?? 0,
                Numero = txtNumero.Text.Trim(),
                Piso = (int)nudPiso.Value,
                TipoHabitacionId = tipoId,
                EstadoOperativo = estado,
                TieneJacuzzi = chkJacuzzi.Checked,
                TieneVistaMar = chkVistaMar.Checked,
                TipoHabitacion = _tipos.FirstOrDefault(t => t.Id == tipoId)
            };
        }

        private async Task GuardarAsync()
        {
            var hab = LeerFormulario();
            if (string.IsNullOrWhiteSpace(hab.Numero))
            {
                MessageBox.Show("Ingrese el número de habitación.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_habitaciones.Any(h => h.Numero == hab.Numero))
            {
                MessageBox.Show($"La habitación {hab.Numero} ya existe.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                await ApiClient.PostAsync("api/habitaciones", hab);
                await CargarTodoAsync();
                Limpiar();
                MessageBox.Show("Habitación registrada.", "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                hab.Id = _habitaciones.Count > 0 ? _habitaciones.Max(x => x.Id) + 1 : 1;
                _habitaciones.Add(hab);
                RefrescarTabla();
                await RenderizarMapaAsync();
                Limpiar();
                MessageBox.Show("Habitación registrada correctamente (modo local).", "Posada del Roble", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "No se pudo registrar la habitación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task ModificarAsync()
        {
            if (_idSeleccionado == null)
            {
                MessageBox.Show("Seleccione una habitación.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var hab = LeerFormulario();
            try
            {
                await ApiClient.PutAsync($"api/habitaciones/{_idSeleccionado}", hab);
                await CargarTodoAsync();
                MessageBox.Show("Habitación actualizada.", "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                var idx = _habitaciones.FindIndex(x => x.Id == _idSeleccionado);
                if (idx >= 0) _habitaciones[idx] = hab;
                RefrescarTabla();
                await RenderizarMapaAsync();
                MessageBox.Show("Habitación actualizada (modo local).", "Éxito", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "No se pudo actualizar la habitación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private async Task DesactivarAsync()
        {
            if (_idSeleccionado == null)
            {
                MessageBox.Show("Seleccione una habitación para desactivar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                await ApiClient.DeleteAsync($"api/habitaciones/{_idSeleccionado}");
                await CargarTodoAsync();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                var hab = _habitaciones.FirstOrDefault(x => x.Id == _idSeleccionado);
                if (hab != null) hab.EstadoOperativo = EstadoHabitacion.Bloqueada;
                RefrescarTabla();
                await RenderizarMapaAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "No se pudo desactivar la habitación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            MessageBox.Show("Habitación marcada como Bloqueada.", "Estado actualizado", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
