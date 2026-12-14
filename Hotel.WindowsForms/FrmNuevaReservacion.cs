using Hotel.Dominio.DTOs;
using Hotel.Dominio.Entidades;
using Hotel.Dominio.Enums;
using Hotel.Dominio.Reglas;
using Hotel.Dominio.ValueObjects;
using Hotel.WindowsForms.Servicios;

namespace Hotel.WindowsForms
{
    public partial class FrmNuevaReservacion : Form
    {
        private List<TipoHabitacion> _tipos = new();
        private List<HabitacionDisponibleDto> _disponibles = new();
        private Cliente? _clienteActual;
        private bool _sincronizando;
        private decimal _ultimoTotalCotizado;
        private CotizacionDto? _ultimaCotizacion;
        private string? _ultimoTipoAplicado;

        private sealed record InfoTarifaTipo(
            string Nombre,
            string Descripcion,
            int AdultosBase,
            int NinosBase,
            decimal PrecioAdulto,
            decimal PrecioNino);

        private static readonly List<InfoTarifaTipo> _tarifasPorTipo = new()
        {
            new("Simple", "Habitación individual rústica con cama Queen, Wi-Fi 6 y frigobar", 2, 0, 22500m, 12000m),
            new("Doble Estándar", "Dos camas matrimoniales en madera de roble, Wi-Fi 6 y frigobar", 3, 1, 25000m, 15000m),
            new("Suite Ejecutiva", "Cama King con dosel, balcón, jacuzzi térmico y vista al mar", 2, 2, 47500m, 20000m),
            new("Suite Presidencial", "Piso alto de lujo, sala con chimenea, jacuzzi, vista al mar y frigobar", 4, 2, 52500m, 25000m),
            new("Familiar", "Dos ambientes amplios conectados, ideal para familias y grupos", 5, 3, 28000m, 16000m)
        };

        private sealed class ItemComboHabitacion
        {
            public int Id { get; set; }
            public string Texto { get; set; } = string.Empty;
        }

        public FrmNuevaReservacion()
        {
            InitializeComponent();
            TemaAdminRustico.AplicarEsteticaSubFormulario(
                this,
                "Nueva Reservación Administrativa",
                "Asistente de fechas, huéspedes, cotización y plan de pago",
                TipoPaisajeAdmin.PrincipalHero);
            InicializarCombosHuespedes();
            ConfigurarEventos();
        }

        private void InicializarCombosHuespedes()
        {
            _sincronizando = true;
            cmbAdultos.Items.Clear();
            for (int i = 1; i <= 6; i++) cmbAdultos.Items.Add(i);
            cmbAdultos.SelectedItem = 2;

            cmbNinos.Items.Clear();
            for (int i = 0; i <= 4; i++) cmbNinos.Items.Add(i);
            cmbNinos.SelectedItem = 0;
            _sincronizando = false;
        }

        private void ConfigurarEventos()
        {
            calFechas.SelectionStart = DateTime.Today.AddDays(1);
            calFechas.SelectionEnd = DateTime.Today.AddDays(3);
            cmbTipoDocumento.SelectedIndex = 0;
            cmbMonedaReserva.SelectedIndex = 0;
            if (cmbPlazoTasaCero.Items.Count > 0)
                cmbPlazoTasaCero.SelectedIndex = 0;

            cmbMonedaReserva.SelectedIndexChanged += (s, e) =>
            {
                if (_sincronizando) return;
                ActualizarResumenPreciosYDescripcion(ObtenerTipoSeleccionadoActual());
                RenderizarCotizacion();
            };
            rbContado.CheckedChanged += (s, e) => ActualizarTextoPlanPago();
            rbTasaCero.CheckedChanged += (s, e) =>
            {
                cmbPlazoTasaCero.Enabled = rbTasaCero.Checked;
                ActualizarTextoPlanPago();
            };
            cmbPlazoTasaCero.SelectedIndexChanged += (s, e) => ActualizarTextoPlanPago();

            RestringirSoloNumeros(txtNumeroDocumento, 10);
            RestringirSoloNumeros(txtTelefono, 8);

            Load += async (s, e) => await InicializarAsync();
            btnBuscarDisponibles.Click += async (s, e) => await BuscarDisponiblesAsync();
            btnBuscarCliente.Click += async (s, e) => await BuscarClienteAsync();

            cmbTipoHabitacion.SelectedIndexChanged += async (s, e) =>
            {
                if (_sincronizando) return;
                _sincronizando = true;
                nudCantidadHabitaciones.Value = 1;
                _sincronizando = false;
                AplicarPresetSegunTipo(cmbTipoHabitacion.Text, cambiarHuespedes: true);
                await BuscarDisponiblesAsync();
            };

            cmbHabitacion.SelectedIndexChanged += (s, e) =>
            {
                if (_sincronizando) return;
                if (cmbHabitacion.SelectedValue is int habId)
                {
                    SincronizarSeleccionTabla(habId);
                    var hab = _disponibles.FirstOrDefault(x => x.Id == habId);
                    if (hab != null)
                    {
                        bool cambioTipo = !string.Equals(hab.Tipo, _ultimoTipoAplicado, StringComparison.OrdinalIgnoreCase);
                        if (cambioTipo)
                        {
                            _sincronizando = true;
                            nudCantidadHabitaciones.Value = 1;
                            _sincronizando = false;
                        }
                        ActualizarPanelMultiHabitacion(cambiarHuespedes: cambioTipo);
                    }
                }
            };

            dgvDisponibles.SelectionChanged += (s, e) =>
            {
                if (_sincronizando || dgvDisponibles.CurrentRow == null || dgvDisponibles.CurrentRow.Index < 0) return;
                int id = Convert.ToInt32(dgvDisponibles.CurrentRow.Cells[0].Value);
                _sincronizando = true;
                cmbHabitacion.SelectedValue = id;
                _sincronizando = false;

                var hab = _disponibles.FirstOrDefault(x => x.Id == id);
                if (hab != null)
                {
                    bool cambioTipo = !string.Equals(hab.Tipo, _ultimoTipoAplicado, StringComparison.OrdinalIgnoreCase);
                    if (cambioTipo)
                    {
                        _sincronizando = true;
                        nudCantidadHabitaciones.Value = 1;
                        _sincronizando = false;
                    }
                    ActualizarPanelMultiHabitacion(cambiarHuespedes: cambioTipo);
                }
            };

            nudCantidadHabitaciones.ValueChanged += (s, e) =>
            {
                if (_sincronizando) return;
                ActualizarPanelMultiHabitacion(cambiarHuespedes: false);
            };

            cmbAdultos.SelectedIndexChanged += (s, e) =>
            {
                if (_sincronizando) return;
                string tipo = ObtenerTipoSeleccionadoActual();
                int maxTotal = ObtenerCapacidadMaximaTotal(tipo);
                int adultos = cmbAdultos.SelectedItem is int a ? Math.Clamp(a, 1, maxTotal) : 1;
                int ninosPrev = cmbNinos.SelectedItem is int n ? n : 0;
                _sincronizando = true;
                ReconstruirComboNinos(maxTotal, adultos, ninosPrev);
                _sincronizando = false;
                ActualizarResumenPreciosYDescripcion(tipo);
            };

            cmbNinos.SelectedIndexChanged += (s, e) =>
            {
                if (!_sincronizando) ActualizarResumenPreciosYDescripcion(ObtenerTipoSeleccionadoActual());
            };

            btnAnterior.Click += (s, e) =>
            {
                if (tabAsistente.SelectedIndex > 0)
                    tabAsistente.SelectedIndex--;
            };

            btnSiguiente.Click += async (s, e) =>
            {
                if (tabAsistente.SelectedIndex < tabAsistente.TabCount - 1)
                {
                    tabAsistente.SelectedIndex++;
                    if (tabAsistente.SelectedIndex == 2)
                        await ActualizarCotizacionAsync();
                }
            };

            tabAsistente.SelectedIndexChanged += async (s, e) =>
            {
                if (tabAsistente.SelectedIndex == 2)
                    await ActualizarCotizacionAsync();
            };

            btnConfirmar.Click += async (s, e) => await ConfirmarReservacionAsync();
        }

        private static void RestringirSoloNumeros(TextBox caja, int maxDigitos)
        {
            caja.MaxLength = maxDigitos;
            caja.KeyPress += (s, e) =>
            {
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                    e.Handled = true;
            };
            caja.TextChanged += (s, e) =>
            {
                string limpio = new string(caja.Text.Where(char.IsDigit).Take(maxDigitos).ToArray());
                if (caja.Text != limpio)
                {
                    int pos = Math.Min(caja.SelectionStart, limpio.Length);
                    caja.Text = limpio;
                    caja.SelectionStart = pos;
                }
            };
        }

        private string ObtenerTipoSeleccionadoActual()
        {
            var hab = HabitacionSeleccionada();
            if (hab != null && !string.IsNullOrWhiteSpace(hab.Tipo))
                return hab.Tipo;
            return cmbTipoHabitacion.Text;
        }

        private InfoTarifaTipo BuscarInfoTarifa(string? nombreTipo)
        {
            if (!string.IsNullOrWhiteSpace(nombreTipo))
            {
                var encontrada = _tarifasPorTipo.FirstOrDefault(t =>
                    t.Nombre.Equals(nombreTipo, StringComparison.OrdinalIgnoreCase));
                if (encontrada != null) return encontrada;
            }
            return _tarifasPorTipo[0];
        }

        private int ObtenerCapacidadMaxima(string? nombreTipo)
        {
            var info = BuscarInfoTarifa(nombreTipo);
            var tipoEntidad = _tipos.FirstOrDefault(t => t.Nombre.Equals(info.Nombre, StringComparison.OrdinalIgnoreCase));
            int capTotal = tipoEntidad?.CapacidadTotal ?? (info.AdultosBase + info.NinosBase);
            return Math.Max(1, capTotal);
        }

        private int ObtenerCantidadHabitaciones()
            => Math.Max(1, (int)nudCantidadHabitaciones.Value);

        private int ObtenerCapacidadMaximaTotal(string? nombreTipo)
            => ObtenerCapacidadMaxima(nombreTipo) * ObtenerCantidadHabitaciones();

        private List<HabitacionDisponibleDto> ObtenerDisponiblesMismoTipo()
        {
            var principal = HabitacionSeleccionada();
            if (principal == null)
                return new List<HabitacionDisponibleDto>();

            return _disponibles
                .Where(h => h.Tipo.Equals(principal.Tipo, StringComparison.OrdinalIgnoreCase))
                .OrderBy(h => h.Id == principal.Id ? 0 : 1)
                .ThenBy(h => h.Piso)
                .ThenBy(h => h.Numero)
                .ToList();
        }

        private List<HabitacionDisponibleDto> ObtenerHabitacionesSeleccionadas()
            => ObtenerDisponiblesMismoTipo().Take(ObtenerCantidadHabitaciones()).ToList();

        private void ActualizarPanelMultiHabitacion(bool cambiarHuespedes)
        {
            var mismoTipo = ObtenerDisponiblesMismoTipo();
            int disp = mismoTipo.Count;
            int maxPermitido = Math.Max(1, disp);

            _sincronizando = true;
            nudCantidadHabitaciones.Maximum = maxPermitido;
            int cantActual = (int)nudCantidadHabitaciones.Value;
            if (cantActual < 1 || cantActual > maxPermitido)
                nudCantidadHabitaciones.Value = Math.Clamp(cantActual, 1, maxPermitido);
            nudCantidadHabitaciones.Enabled = disp > 1;
            _sincronizando = false;

            lblDisponiblesTipo.Text = $"Disp: {disp}";

            string tipo = ObtenerTipoSeleccionadoActual();
            int maxPorHab = ObtenerCapacidadMaxima(tipo);
            int cantHab = ObtenerCantidadHabitaciones();
            int maxTotal = maxPorHab * cantHab;

            AplicarPresetSegunTipo(tipo, cambiarHuespedes);

            lblLimitePorHab.Text = $"Límite x hab.: Máx. {maxPorHab} pers.";
            lblLimiteTotal.Text = $"Capacidad total: Máx. {maxTotal} pers.";

            if (disp == 0)
            {
                txtHabitacionesAsignadas.Text = "Sin habitaciones disponibles para estas fechas.";
            }
            else if (cantHab == 1)
            {
                var h = mismoTipo[0];
                txtHabitacionesAsignadas.Text = $"1 habitación ({h.Tipo}):\r\nHab. {h.Numero} (Piso {h.Piso})\r\nMáx. {maxPorHab} pers./hab.";
            }
            else
            {
                var seleccionadas = mismoTipo.Take(cantHab).ToList();
                string nums = string.Join(", ", seleccionadas.Select(x => x.Numero));
                txtHabitacionesAsignadas.Text =
                    $"{seleccionadas.Count} habitaciones ({seleccionadas[0].Tipo}) en 1 sola factura:\r\n" +
                    $"Habs. {nums}\r\n" +
                    $"Capacidad combinada: hasta {maxTotal} personas ({maxPorHab} x hab.).";
            }
        }

        private void ReconstruirComboNinos(int maxCapacidad, int adultos, int ninosDeseados)
        {
            int maxNinos = Math.Max(0, maxCapacidad - adultos);
            cmbNinos.Items.Clear();
            for (int i = 0; i <= maxNinos; i++) cmbNinos.Items.Add(i);
            cmbNinos.SelectedItem = Math.Clamp(ninosDeseados, 0, maxNinos);
        }

        private void AplicarPresetSegunTipo(string? nombreTipo, bool cambiarHuespedes)
        {
            var info = BuscarInfoTarifa(nombreTipo);
            _ultimoTipoAplicado = info.Nombre;
            int maxCapacidad = ObtenerCapacidadMaximaTotal(info.Nombre);
            nudHuespedes.Maximum = maxCapacidad;

            int adActual = cambiarHuespedes
                ? Math.Min(2, maxCapacidad)
                : (cmbAdultos.SelectedItem is int a ? Math.Clamp(a, 1, maxCapacidad) : Math.Min(2, maxCapacidad));
            int niDeseado = cambiarHuespedes
                ? 0
                : (cmbNinos.SelectedItem is int n ? n : 0);

            _sincronizando = true;
            if (cmbAdultos.Items.Count != maxCapacidad)
            {
                cmbAdultos.Items.Clear();
                for (int i = 1; i <= maxCapacidad; i++) cmbAdultos.Items.Add(i);
            }
            cmbAdultos.SelectedItem = adActual;
            ReconstruirComboNinos(maxCapacidad, adActual, niDeseado);
            _sincronizando = false;

            ActualizarResumenPreciosYDescripcion(info.Nombre);
        }

        private Moneda MonedaSeleccionada()
            => cmbMonedaReserva.SelectedIndex == 1 ? Moneda.USD : Moneda.CRC;

        private string FormatearSegunMoneda(decimal montoCrc)
        {
            var moneda = MonedaSeleccionada();
            decimal convertido = ConversorMoneda.ConvertirDesdeColones(montoCrc, moneda);
            return ConversorMoneda.Formatear(convertido, moneda);
        }

        private void ActualizarResumenPreciosYDescripcion(string? nombreTipo)
        {
            var info = BuscarInfoTarifa(nombreTipo);
            var tipoEntidad = _tipos.FirstOrDefault(t => t.Nombre.Equals(info.Nombre, StringComparison.OrdinalIgnoreCase));
            int maxPorHab = Math.Max(1, tipoEntidad?.CapacidadTotal ?? (info.AdultosBase + info.NinosBase));
            int maxCapacidad = maxPorHab * ObtenerCantidadHabitaciones();
            nudHuespedes.Maximum = maxCapacidad;

            int adultos = cmbAdultos.SelectedItem is int a ? Math.Clamp(a, 1, maxCapacidad) : Math.Min(2, maxCapacidad);
            int maxNinos = Math.Max(0, maxCapacidad - adultos);
            int ninos = cmbNinos.SelectedItem is int n ? Math.Clamp(n, 0, maxNinos) : 0;
            int totalHuespedes = Math.Clamp(adultos + ninos, 1, maxCapacidad);
            nudHuespedes.Value = Math.Clamp(totalHuespedes, (int)nudHuespedes.Minimum, (int)nudHuespedes.Maximum);

            lblPreciosInfo.Text = MonedaSeleccionada() == Moneda.USD
                ? $"Adulto: ${ConversorMoneda.ColonesADolares(info.PrecioAdulto):N2} · Niño: ${ConversorMoneda.ColonesADolares(info.PrecioNino):N2} | Máx. {maxPorHab}/hab."
                : $"Adulto: ₡{info.PrecioAdulto:N0} · Niño: ₡{info.PrecioNino:N0} | Máx. {maxPorHab}/hab.";

            txtDescripcionHabitacion.Text = !string.IsNullOrWhiteSpace(tipoEntidad?.Descripcion)
                ? tipoEntidad.Descripcion
                : info.Descripcion;
        }

        private void SincronizarSeleccionTabla(int habitacionId)
        {
            _sincronizando = true;
            foreach (DataGridViewRow fila in dgvDisponibles.Rows)
            {
                if (Convert.ToInt32(fila.Cells[0].Value) == habitacionId)
                {
                    fila.Selected = true;
                    dgvDisponibles.CurrentCell = fila.Cells[1];
                    break;
                }
            }
            _sincronizando = false;
        }

        private async Task InicializarAsync()
        {
            try
            {
                var tc = await ApiClient.GetAsync<TipoCambioDto>("api/reservaciones/tipo-cambio");
                if (tc != null && tc.TipoCambioUsd > 0)
                    ConversorMoneda.ActualizarTipoCambio(tc.TipoCambioUsd);
            }
            catch
            {
            }

            try
            {
                _tipos = await ApiClient.GetAsync<List<TipoHabitacion>>("api/tiposhabitacion") ?? new();
            }
            catch
            {
                _tipos = _tarifasPorTipo.Select((t, idx) => new TipoHabitacion
                {
                    Id = idx + 1,
                    Nombre = t.Nombre,
                    Descripcion = t.Descripcion,
                    CapacidadAdultos = t.AdultosBase,
                    CapacidadNinos = t.NinosBase,
                    PrecioBasePorNoche = (t.AdultosBase * t.PrecioAdulto) + (t.NinosBase * t.PrecioNino)
                }).ToList();
            }

            _sincronizando = true;
            if (TemaAdminRustico.EstaCerradoODispuesto(this, cmbTipoHabitacion, dgvDisponibles))
            {
                _sincronizando = false;
                return;
            }

            var opciones = new List<TipoHabitacion> { new() { Id = 0, Nombre = "Todos" } };
            opciones.AddRange(_tipos);
            cmbTipoHabitacion.DataSource = opciones;
            cmbTipoHabitacion.DisplayMember = "Nombre";
            cmbTipoHabitacion.ValueMember = "Id";
            _sincronizando = false;

            await BuscarDisponiblesAsync();
            if (TemaAdminRustico.EstaCerradoODispuesto(this)) return;

            ActualizarPanelMultiHabitacion(cambiarHuespedes: true);
        }

        private (DateTime entrada, DateTime salida) ObtenerFechas()
        {
            var ini = calFechas.SelectionStart.Date;
            var fin = calFechas.SelectionEnd.Date;
            if (fin <= ini) fin = ini.AddDays(1);
            return (ini, fin);
        }

        private int ObtenerCantidadHuespedes()
        {
            int adultos = cmbAdultos.SelectedItem is int a ? a : 1;
            int ninos = cmbNinos.SelectedItem is int n ? n : 0;
            return Math.Max(1, adultos + ninos);
        }

        private async Task BuscarDisponiblesAsync()
        {
            var (entrada, salida) = ObtenerFechas();
            int cantHab = ObtenerCantidadHabitaciones();
            int huespedes = ObtenerCantidadHuespedes();
            int? tipoId = cmbTipoHabitacion.SelectedValue is int id && id > 0 ? id : null;
            int huespedesConsulta = tipoId.HasValue || cantHab > 1
                ? 1
                : Math.Max(1, huespedes);

            try
            {
                string url = $"api/habitaciones/disponibles?entrada={entrada:yyyy-MM-dd}&salida={salida:yyyy-MM-dd}&huespedes={huespedesConsulta}";
                if (tipoId.HasValue) url += $"&tipoId={tipoId.Value}";
                _disponibles = await ApiClient.GetAsync<List<HabitacionDisponibleDto>>(url) ?? new();
            }
            catch
            {
                var ocupadasEnFechas = ApiClient.ReservacionesLocales
                    .Where(r => r.Estado != EstadoReservacion.Cancelada
                             && r.Estado != EstadoReservacion.Completada
                             && r.FechaInicio < salida && entrada < r.FechaFin)
                    .SelectMany(r => r.ObtenerHabitacionIds())
                    .ToHashSet();

                _disponibles = CatalogoLocal.Habitaciones
                    .Where(h => !h.FueraDeServicio
                             && h.EstadoOperativo != EstadoHabitacion.Ocupada
                             && !ocupadasEnFechas.Contains(h.Id))
                    .Select(h =>
                    {
                        var info = BuscarInfoTarifa(CatalogoLocal.NombreTipo(h.TipoHabitacionId));
                        return new HabitacionDisponibleDto
                        {
                            Id = h.Id,
                            Numero = h.Numero,
                            Piso = h.Piso,
                            Tipo = CatalogoLocal.NombreTipo(h.TipoHabitacionId),
                            Capacidad = CatalogoLocal.CapacidadTipo(h.TipoHabitacionId),
                            PrecioBasePorNoche = (info.AdultosBase * info.PrecioAdulto) + (info.NinosBase * info.PrecioNino),
                            TieneJacuzzi = h.TieneJacuzzi,
                            TieneVistaMar = h.TieneVistaMar
                        };
                    })
                    .Where(h => h.Capacidad >= huespedesConsulta)
                    .OrderBy(h => h.Piso).ThenBy(h => h.Numero)
                    .ToList();

                if (tipoId.HasValue)
                {
                    var nombreFiltro = _tipos.FirstOrDefault(t => t.Id == tipoId.Value)?.Nombre;
                    if (!string.IsNullOrWhiteSpace(nombreFiltro))
                        _disponibles = _disponibles.Where(h => h.Tipo == nombreFiltro).ToList();
                }
            }

            if (IsDisposed || Disposing || !IsHandleCreated || dgvDisponibles.IsDisposed || dgvDisponibles.Disposing)
                return;

            if (dgvDisponibles.Columns.Count == 0)
            {
                dgvDisponibles.Columns.AddRange(new DataGridViewColumn[]
                {
                    colHabId, colHabNumero, colHabPiso, colHabTipo, colHabCapacidad, colHabPrecio
                });
            }

            _sincronizando = true;
            dgvDisponibles.Rows.Clear();
            foreach (var h in _disponibles)
            {
                dgvDisponibles.Rows.Add(h.Id, h.Numero, h.Piso, h.Tipo, $"Máx. {h.Capacidad} pers.", $"₡{h.PrecioBasePorNoche:N2}");
            }

            var itemsCombo = _disponibles.Select(h => new ItemComboHabitacion
            {
                Id = h.Id,
                Texto = $"Hab. {h.Numero} - {h.Tipo} (Máx. {h.Capacidad} pers.)"
            }).ToList();

            cmbHabitacion.DataSource = null;
            cmbHabitacion.DataSource = itemsCombo;
            cmbHabitacion.DisplayMember = "Texto";
            cmbHabitacion.ValueMember = "Id";
            _sincronizando = false;

            ActualizarPanelMultiHabitacion(cambiarHuespedes: false);
        }

        private HabitacionDisponibleDto? HabitacionSeleccionada()
        {
            if (cmbHabitacion.SelectedValue is int idCombo)
            {
                var porCombo = _disponibles.FirstOrDefault(x => x.Id == idCombo);
                if (porCombo != null) return porCombo;
            }

            if (dgvDisponibles.CurrentRow == null || dgvDisponibles.CurrentRow.Index < 0)
                return _disponibles.FirstOrDefault();

            int id = Convert.ToInt32(dgvDisponibles.CurrentRow.Cells[0].Value);
            return _disponibles.FirstOrDefault(x => x.Id == id);
        }

        private async Task BuscarClienteAsync()
        {
            string doc = txtNumeroDocumento.Text.Trim();
            if (string.IsNullOrWhiteSpace(doc))
            {
                MessageBox.Show("Ingrese el número de documento a buscar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                var encontrados = await ApiClient.GetAsync<List<Cliente>>($"api/clientes?buscar={Uri.EscapeDataString(doc)}") ?? new();
                if (TemaAdminRustico.EstaCerradoODispuesto(this, cmbTipoDocumento, txtNumeroDocumento, txtNombres, txtApellidos))
                    return;

                _clienteActual = encontrados.FirstOrDefault(c => c.NumeroDocumento.Equals(doc, StringComparison.OrdinalIgnoreCase))
                    ?? encontrados.FirstOrDefault();

                if (_clienteActual != null)
                {
                    cmbTipoDocumento.SelectedItem = _clienteActual.TipoDocumento.ToString();
                    txtNumeroDocumento.Text = _clienteActual.NumeroDocumento;
                    txtNombres.Text = _clienteActual.Nombres;
                    txtApellidos.Text = _clienteActual.Apellidos;
                    txtEmail.Text = _clienteActual.Email ?? "";
                    txtTelefono.Text = _clienteActual.Telefono ?? "";
                    MessageBox.Show("Datos del cliente cargados.", "Cliente encontrado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show("No se encontró el cliente; complete los campos para registrarlo.", "Nuevo cliente", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch
            {
                MessageBox.Show("Complete los datos del cliente para continuar.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private async Task ActualizarCotizacionAsync()
        {
            var seleccionadas = ObtenerHabitacionesSeleccionadas();
            var hab = seleccionadas.FirstOrDefault() ?? HabitacionSeleccionada();
            if (hab == null) return;

            var (entrada, salida) = ObtenerFechas();
            int cantHab = Math.Max(1, seleccionadas.Count);
            int huespedes = ObtenerCantidadHuespedes();

            CotizacionDto? cot = null;
            try
            {
                cot = await ApiClient.PostAsync<CotizarReservacionDto, CotizacionDto>("api/reservaciones/cotizar", new CotizarReservacionDto
                {
                    HabitacionId = hab.Id,
                    ClienteId = _clienteActual?.Id,
                    FechaInicio = entrada,
                    FechaFin = salida,
                    CantidadHuespedes = huespedes,
                    CantidadHabitaciones = cantHab,
                    Moneda = MonedaSeleccionada()
                });
            }
            catch
            {
            }

            if (TemaAdminRustico.EstaCerradoODispuesto(this, lblNoches, lblTotal, lblDetallePlanPago))
                return;

            _ultimaCotizacion = cot ?? CalculadoraCosto.Calcular(new RangoFechas(entrada, salida), hab.PrecioBasePorNoche, huespedes, false, MonedaSeleccionada(), cantHab);
            _ultimoTotalCotizado = _ultimaCotizacion.Total;
            RenderizarCotizacion();
        }

        private void RenderizarCotizacion()
        {
            var seleccionadas = ObtenerHabitacionesSeleccionadas();
            var hab = seleccionadas.FirstOrDefault() ?? HabitacionSeleccionada();
            int cantHab = Math.Max(1, seleccionadas.Count);
            if (hab != null)
            {
                lblResumenHabitaciones.Text = cantHab > 1
                    ? $"1 factura ({cantHab}x {hab.Tipo}): Habs. {string.Join(", ", seleccionadas.Select(h => h.Numero))} (Máx. {hab.Capacidad * cantHab} pers.)"
                    : $"Habitación: Hab. {hab.Numero} ({hab.Tipo}) — Máx. {hab.Capacidad} pers.";
            }
            else
            {
                lblResumenHabitaciones.Text = "Habitaciones (1 sola factura): -";
            }

            if (_ultimaCotizacion == null)
            {
                ActualizarTextoPlanPago();
                return;
            }

            lblNoches.Text = _ultimaCotizacion.Noches.ToString();
            lblTarifaBase.Text = FormatearSegunMoneda(_ultimaCotizacion.TarifaBase);
            lblRecargo.Text = FormatearSegunMoneda(_ultimaCotizacion.RecargoPersonasExtra);
            lblDescuento.Text = FormatearSegunMoneda(_ultimaCotizacion.Descuento);
            lblSubtotal.Text = FormatearSegunMoneda(_ultimaCotizacion.Subtotal);
            lblIva.Text = FormatearSegunMoneda(_ultimaCotizacion.Iva);
            lblTotal.Text = FormatearSegunMoneda(_ultimaCotizacion.Total);
            lblAnticipo.Text = FormatearSegunMoneda(_ultimaCotizacion.AnticipoMinimo);

            ActualizarTextoPlanPago();
        }

        private int ObtenerMesesTasaCero()
        {
            string texto = cmbPlazoTasaCero.SelectedItem?.ToString() ?? "3 Meses";
            if (texto.StartsWith("12")) return 12;
            if (texto.StartsWith("6")) return 6;
            return 3;
        }

        private string ObtenerResumenPlanPago()
        {
            var moneda = MonedaSeleccionada();
            decimal totalMostrar = ConversorMoneda.ConvertirDesdeColones(_ultimoTotalCotizado, moneda);
            string simbolo = ConversorMoneda.Simbolo(moneda);

            if (rbContado.Checked)
                return $"Pago de Contado ({simbolo}{totalMostrar:N2} {moneda})";

            int meses = ObtenerMesesTasaCero();
            decimal cuota = meses > 0 ? Math.Round(totalMostrar / meses, 2) : totalMostrar;
            return $"Tasa Cero a {meses} meses ({simbolo}{cuota:N2} {moneda} / mes)";
        }

        private void ActualizarTextoPlanPago()
        {
            var moneda = MonedaSeleccionada();
            var monedaAlterna = moneda == Moneda.USD ? Moneda.CRC : Moneda.USD;
            decimal totalMostrar = ConversorMoneda.ConvertirDesdeColones(_ultimoTotalCotizado, moneda);
            decimal equiv = ConversorMoneda.ConvertirDesdeColones(_ultimoTotalCotizado, monedaAlterna);
            string simbolo = ConversorMoneda.Simbolo(moneda);
            string equivTexto = $"{ConversorMoneda.Formatear(equiv, monedaAlterna)} {monedaAlterna} (TC ₡{ConversorMoneda.TipoCambioUsdActual:N2})";

            if (rbContado.Checked)
            {
                lblDetallePlanPago.Text =
                    $"Modalidad: Pago de Contado (100%)\r\n" +
                    $"Total a cancelar: {simbolo}{totalMostrar:N2} ({moneda})\r\n" +
                    $"Equivalente: {equivTexto}";
            }
            else
            {
                int meses = ObtenerMesesTasaCero();
                decimal cuota = meses > 0 ? Math.Round(totalMostrar / meses, 2) : totalMostrar;
                lblDetallePlanPago.Text =
                    $"Modalidad: Tasa Cero ({meses} Meses)\r\n" +
                    $"Cuota mensual: {simbolo}{cuota:N2} / mes\r\n" +
                    $"Total: {simbolo}{totalMostrar:N2} ({moneda})\r\n" +
                    $"Equivalente: {equivTexto}";
            }
        }

        private async Task ConfirmarReservacionAsync()
        {
            var seleccionadas = ObtenerHabitacionesSeleccionadas();
            int cantSolicitada = ObtenerCantidadHabitaciones();
            var hab = seleccionadas.FirstOrDefault() ?? HabitacionSeleccionada();
            if (hab == null || seleccionadas.Count < cantSolicitada)
            {
                MessageBox.Show(
                    $"Solo hay {seleccionadas.Count} habitación(es) disponible(s) de ese tipo para las fechas indicadas (solicitó {cantSolicitada}).",
                    "Validación",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                tabAsistente.SelectedIndex = 0;
                return;
            }

            if (string.IsNullOrWhiteSpace(txtNumeroDocumento.Text) ||
                string.IsNullOrWhiteSpace(txtNombres.Text) ||
                string.IsNullOrWhiteSpace(txtApellidos.Text))
            {
                MessageBox.Show("Complete el documento, nombres y apellidos del cliente en el paso 2.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                tabAsistente.SelectedIndex = 1;
                return;
            }

            if (_clienteActual == null)
            {
                string telefono = txtTelefono.Text.Trim();
                string email = txtEmail.Text.Trim();
                if (string.IsNullOrWhiteSpace(telefono) || string.IsNullOrWhiteSpace(email) ||
                    !email.Contains('@') || !email.Contains('.'))
                {
                    MessageBox.Show("Para registrar un cliente nuevo debe completar su teléfono y un correo electrónico válido en el paso 2.", "Validación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    tabAsistente.SelectedIndex = 1;
                    return;
                }
            }

            var (entrada, salida) = ObtenerFechas();
            await ActualizarCotizacionAsync();
            if (TemaAdminRustico.EstaCerradoODispuesto(this)) return;

            var monedaElegida = MonedaSeleccionada();
            string planPago = ObtenerResumenPlanPago();
            string obsFinal = string.IsNullOrWhiteSpace(txtObservaciones.Text)
                ? $"Modalidad: {planPago}"
                : $"{txtObservaciones.Text.Trim()} | Modalidad: {planPago}";
            string obsConMoneda = ConversorMoneda.AdjuntarEtiquetaMoneda(obsFinal, monedaElegida);

            try
            {
                if (_clienteActual == null)
                {
                    Enum.TryParse<TipoDocumento>(cmbTipoDocumento.SelectedItem?.ToString(), out var tipoDoc);
                    _clienteActual = await ApiClient.PostAsync<Cliente, Cliente>("api/clientes", new Cliente
                    {
                        TipoDocumento = tipoDoc,
                        NumeroDocumento = txtNumeroDocumento.Text.Trim(),
                        Nombres = txtNombres.Text.Trim(),
                        Apellidos = txtApellidos.Text.Trim(),
                        Email = string.IsNullOrWhiteSpace(txtEmail.Text) ? null : txtEmail.Text.Trim(),
                        Telefono = string.IsNullOrWhiteSpace(txtTelefono.Text) ? null : txtTelefono.Text.Trim()
                    });
                }

                var creada = await ApiClient.PostAsync<CrearReservacionDto, Reservacion>("api/reservaciones", new CrearReservacionDto
                {
                    ClienteId = _clienteActual!.Id,
                    HabitacionId = hab.Id,
                    HabitacionIds = seleccionadas.Select(x => x.Id).ToList(),
                    CantidadHabitaciones = seleccionadas.Count,
                    FechaInicio = entrada,
                    FechaFin = salida,
                    CantidadHuespedes = ObtenerCantidadHuespedes(),
                    Observaciones = obsFinal,
                    Moneda = monedaElegida
                });

                if (creada != null)
                {
                    creada.Cliente ??= _clienteActual;
                    creada.Habitacion ??= new Habitacion
                    {
                        Id = hab.Id,
                        Numero = hab.Numero,
                        Piso = hab.Piso,
                        TipoHabitacion = new TipoHabitacion { Nombre = hab.Tipo }
                    };
                    if (creada.HabitacionesAsignadas.Count == 0)
                    {
                        foreach (var sel in seleccionadas)
                        {
                            creada.HabitacionesAsignadas.Add(new ReservacionHabitacion
                            {
                                ReservacionId = creada.Id,
                                HabitacionId = sel.Id,
                                Habitacion = new Habitacion
                                {
                                    Id = sel.Id,
                                    Numero = sel.Numero,
                                    Piso = sel.Piso,
                                    TipoHabitacion = new TipoHabitacion { Nombre = sel.Tipo }
                                }
                            });
                        }
                    }
                    ApiClient.ReservacionesLocales.RemoveAll(r => r.Codigo == creada.Codigo);
                    ApiClient.ReservacionesLocales.Insert(0, creada);
                }

                if (TemaAdminRustico.EstaCerradoODispuesto(this)) return;

                string resumenHabs = creada?.ResumenHabitaciones()
                    ?? (seleccionadas.Count > 1
                        ? $"Habs. {string.Join(", ", seleccionadas.Select(h => h.Numero))} ({seleccionadas.Count}x {hab.Tipo})"
                        : $"Hab. {hab.Numero} (Piso {hab.Piso})");

                MessageBox.Show(
                    $"Reservación registrada con código {creada?.Codigo}.\n{resumenHabs}\nTotal: {lblTotal.Text} ({monedaElegida}) | {planPago}",
                    "Reservación creada",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                string codigoLocal = $"RES-{entrada.Year}-{Random.Shared.Next(100, 999):D4}";
                int huespedes = ObtenerCantidadHuespedes();
                var cot = CalculadoraCosto.Calcular(new RangoFechas(entrada, salida), hab.PrecioBasePorNoche, huespedes, false, monedaElegida, seleccionadas.Count);

                Enum.TryParse<TipoDocumento>(cmbTipoDocumento.SelectedItem?.ToString(), out var tipoDoc);
                var nuevoCliente = new Cliente
                {
                    Id = ApiClient.ReservacionesLocales.Count + 1,
                    TipoDocumento = tipoDoc,
                    NumeroDocumento = txtNumeroDocumento.Text.Trim(),
                    Nombres = txtNombres.Text.Trim(),
                    Apellidos = txtApellidos.Text.Trim(),
                    Email = string.IsNullOrWhiteSpace(txtEmail.Text) ? null : txtEmail.Text.Trim(),
                    Telefono = string.IsNullOrWhiteSpace(txtTelefono.Text) ? null : txtTelefono.Text.Trim()
                };

                var resLocal = new Reservacion
                {
                    Id = ApiClient.ReservacionesLocales.Count + 1,
                    Codigo = codigoLocal,
                    HabitacionId = hab.Id,
                    ClienteId = nuevoCliente.Id,
                    FechaInicio = entrada,
                    FechaFin = salida,
                    Estado = EstadoReservacion.Confirmada,
                    CostoTotal = cot.Total,
                    CantidadHuespedes = huespedes,
                    Observaciones = obsConMoneda,
                    Cliente = nuevoCliente,
                    Habitacion = new Habitacion
                    {
                        Id = hab.Id,
                        Numero = hab.Numero,
                        Piso = hab.Piso,
                        TipoHabitacion = new TipoHabitacion { Nombre = hab.Tipo }
                    },
                    HabitacionesAsignadas = seleccionadas.Select(sel => new ReservacionHabitacion
                    {
                        HabitacionId = sel.Id,
                        Habitacion = new Habitacion
                        {
                            Id = sel.Id,
                            Numero = sel.Numero,
                            Piso = sel.Piso,
                            TipoHabitacion = new TipoHabitacion { Nombre = sel.Tipo }
                        }
                    }).ToList()
                };
                ApiClient.ReservacionesLocales.Insert(0, resLocal);

                foreach (var sel in seleccionadas)
                {
                    var habLocal = CatalogoLocal.Habitaciones.FirstOrDefault(h => h.Id == sel.Id);
                    if (habLocal != null && habLocal.EstadoOperativo == EstadoHabitacion.Disponible)
                        habLocal.EstadoOperativo = EstadoHabitacion.Reservada;
                }

                MessageBox.Show(
                    $"Reservación registrada exitosamente con código {codigoLocal}.\n{resLocal.ResumenHabitaciones()} | Total: {lblTotal.Text} ({monedaElegida})\n{planPago}",
                    "Reservación registrada",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "No se pudo confirmar la reservación", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
