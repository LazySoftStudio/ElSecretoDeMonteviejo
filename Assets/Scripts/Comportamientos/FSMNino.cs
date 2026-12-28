using Action = System.Action;
using UnityEngine;
using BehaviourAPI.Core;
using BehaviourAPI.Core.Actions;
using BehaviourAPI.Core.Perceptions;
using BehaviourAPI.UnityToolkit;
using BehaviourAPI.StateMachines;
using BehaviourAPI.BehaviourTrees;
using BehaviourAPI.UtilitySystems;

// Comportamiento de los niños: el mismo script para todos. Las acciones y percepciones están en Nino
[RequireComponent(typeof(Nino))]
public class FSMNino : BehaviourRunner
{
	[SerializeField] private Nino m_Nino;

	public PushPerception PeticionDialogo { get; private set; }
	public PushPerception DialogoTerminado { get; private set; }
	public PushPerception AyudaCompletada { get; private set; }
	public PushPerception SeHaCaido { get; private set; }
	public PushPerception SeHaRecuperado { get; private set; }
	public PushPerception HaRecibidoAyuda { get; private set; }
	public PushPerception TurnoTerminado { get; private set; }

	protected override void Init()
	{
		m_Nino = GetComponent<Nino>();

		base.Init();
	}

	protected override BehaviourGraph CreateGraph()
	{
		UtilitySystem USNino = new UtilitySystem(1.3f);
		FSM FSMNino = new FSM();
		FSM FSMJugando = new FSM();
		BehaviourTree BTJugar = new BehaviourTree();

		// ---------------- US NIVEL 1: las necesidades del aldeano genérico. Si no tiene ninguna, juega ----------------

		CurveFactor GanasComer = CrearNecesidad(USNino, "Comer", m_Nino.GanasComer, m_Nino.IrAComer);
		CurveFactor GanasBanio = CrearNecesidad(USNino, "Banio", m_Nino.GanasBanio, m_Nino.IrAlBanio);
		CurveFactor GanasDescansar = CrearNecesidad(USNino, "Descansar", m_Nino.GanasDescansar, m_Nino.IrADescansar);

		MaxFusionFactor MayorNecesidad = USNino.CreateFusion<MaxFusionFactor>(GanasComer, GanasBanio, GanasDescansar);
		LinearCurveFactor GanasJugar = USNino.CreateCurve<LinearCurveFactor>(MayorNecesidad); // cuanta más necesidad, menos ganas de jugar
		GanasJugar.Slope = -1f;
		GanasJugar.YIntercept = 1f;

		SubsystemAction ComportamientoNino_action = new SubsystemAction(FSMNino, false, ExecutionInterruptOptions.Pause); // al volver, reanuda lo que hacía
		USNino.CreateAction("ComportamientoNino", GanasJugar, ComportamientoNino_action);

		// ---------------- FSM NIVEL 2: comportamiento general ----------------

		SubsystemAction Jugando_action = new SubsystemAction(FSMJugando, false, ExecutionInterruptOptions.Pause); // al volver, reanuda lo que hacía
		State Jugando = FSMNino.CreateState("Jugando", Jugando_action);

		FunctionalAction Ayudando_action = new FunctionalAction();
		Ayudando_action.onStarted = m_Nino.Ayudar;
		Ayudando_action.onStopped = m_Nino.TerminarAyuda;
		State Ayudando = FSMNino.CreateState("Ayudando", Ayudando_action);

		FunctionalAction Conversando_action = new FunctionalAction();
		Conversando_action.onStarted = m_Nino.Conversar;
		Conversando_action.onStopped = m_Nino.TerminarConversacion;
		State Conversando = FSMNino.CreateState("Conversando", Conversando_action);

		ConditionPerception NinoLlorandoCerca_perception = new ConditionPerception();
		NinoLlorandoCerca_perception.onCheck = m_Nino.NinoLlorandoCerca;
		StateTransition NinoLlorandoCerca = FSMNino.CreateTransition("NinoLlorandoCerca", Jugando, Ayudando, NinoLlorandoCerca_perception);

		StateTransition AyudaCompletada_1 = FSMNino.CreateTransition("AyudaCompletada_1", Ayudando, Jugando, statusFlags: StatusFlags.None);

		StateTransition PeticionDialogo_1 = FSMNino.CreateTransition("PeticionDialogo_1", Jugando, Conversando, statusFlags: StatusFlags.None);

		StateTransition DialogoTerminado_1 = FSMNino.CreateTransition("DialogoTerminado_1", Conversando, Jugando, statusFlags: StatusFlags.None);

		// ---------------- FSM NIVEL 3: caerse mientras juega ----------------

		SubsystemAction Jugar_action = new SubsystemAction(BTJugar);
		State Jugar = FSMJugando.CreateState("Jugar", Jugar_action);

		FunctionalAction ComprobandoEnergia_action = new FunctionalAction();
		ComprobandoEnergia_action.onStarted = m_Nino.ComprobarEnergia;
		State ComprobandoEnergia = FSMJugando.CreateState("ComprobandoEnergia", ComprobandoEnergia_action);

		FunctionalAction Recuperandose_action = new FunctionalAction();
		Recuperandose_action.onStarted = m_Nino.Recuperarse;
		State Recuperandose = FSMJugando.CreateState("Recuperandose", Recuperandose_action);

		FunctionalAction Llorando_action = new FunctionalAction();
		Llorando_action.onStarted = m_Nino.Llorar;
		Llorando_action.onUnpaused = m_Nino.Llorar;
		State Llorando = FSMJugando.CreateState("Llorando", Llorando_action);

		StateTransition SeHaCaido_1 = FSMJugando.CreateTransition("SeHaCaido_1", Jugar, ComprobandoEnergia, statusFlags: StatusFlags.None);

		ConditionPerception TieneEnergiaSuficiente_perception = new ConditionPerception();
		TieneEnergiaSuficiente_perception.onCheck = m_Nino.TieneEnergiaSuficiente;
		StateTransition TieneEnergiaSuficiente = FSMJugando.CreateTransition("TieneEnergiaSuficiente", ComprobandoEnergia, Recuperandose, TieneEnergiaSuficiente_perception);

		ConditionPerception NoTieneEnergiaSuficiente_perception = new ConditionPerception();
		NoTieneEnergiaSuficiente_perception.onCheck = m_Nino.NoTieneEnergiaSuficiente;
		StateTransition NoTieneEnergiaSuficiente = FSMJugando.CreateTransition("NoTieneEnergiaSuficiente", ComprobandoEnergia, Llorando, NoTieneEnergiaSuficiente_perception);

		StateTransition HaRecibidoAyuda_1 = FSMJugando.CreateTransition("HaRecibidoAyuda_1", Llorando, Recuperandose, statusFlags: StatusFlags.None);

		StateTransition SeHaRecuperado_1 = FSMJugando.CreateTransition("SeHaRecuperado_1", Recuperandose, Jugar, statusFlags: StatusFlags.None);

		// ---------------- BT NIVEL 4: elegir a qué jugar ----------------

		FunctionalAction NoSeHaCaido_action = new FunctionalAction();
		NoSeHaCaido_action.onUpdated = m_Nino.NoSeHaCaido;
		LeafNode NoSeHaCaido = BTJugar.CreateLeafNode("NoSeHaCaido", NoSeHaCaido_action);

		FunctionalAction DecidirJuego_action = new FunctionalAction();
		DecidirJuego_action.onUpdated = m_Nino.DecidirJuego;
		LeafNode DecidirJuego = BTJugar.CreateLeafNode("DecidirJuego", DecidirJuego_action);

		SequencerNode Tobogan = CrearJuego(BTJugar, "Tobogan", m_Nino.ToboganLibre, m_Nino.JugarTobogan, out LeafNode JugarTobogan);
		SequencerNode Columpio = CrearJuego(BTJugar, "Columpio", m_Nino.ColumpioLibre, m_Nino.JugarColumpio, out LeafNode JugarColumpio);
		SequencerNode Caballito = CrearJuego(BTJugar, "Caballito", m_Nino.CaballitoLibre, m_Nino.JugarCaballito, out LeafNode JugarCaballito);
		SequencerNode Balancin = CrearJuego(BTJugar, "Balancin", m_Nino.BalancinLibre, m_Nino.JugarBalancin, out LeafNode JugarBalancin);
		SequencerNode Reunion = CrearJuego(BTJugar, "Reunion", m_Nino.AmigoCerca, m_Nino.Reunirse, out LeafNode Reunirse);
		LeafNode Correr = CrearHojaJugar(BTJugar, "Correr", m_Nino.Correr); // siempre se puede, por eso no pregunta antes

		SelectorNode ElegirActividad = BTJugar.CreateComposite<SelectorNode>("ElegirActividad", false, Tobogan, Columpio, Caballito, Balancin, Reunion, Correr);

		SequencerNode Secuencia = BTJugar.CreateComposite<SequencerNode>("Secuencia", false, NoSeHaCaido, DecidirJuego, ElegirActividad);

		LoopUntilNode LoopUntilFail = BTJugar.CreateDecorator<LoopUntilNode>("LoopUntilFail", Secuencia);
		LoopUntilFail.TargetStatus = Status.Failure;
		BTJugar.SetRootNode(LoopUntilFail);

		// ---------------- PERCEPCIONES PUSH: las lanza Nino ----------------

		PeticionDialogo = new PushPerception(PeticionDialogo_1);
		DialogoTerminado = new PushPerception(DialogoTerminado_1);
		AyudaCompletada = new PushPerception(AyudaCompletada_1);
		SeHaCaido = new PushPerception(SeHaCaido_1);
		SeHaRecuperado = new PushPerception(SeHaRecuperado_1);
		HaRecibidoAyuda = new PushPerception(HaRecibidoAyuda_1);
		TurnoTerminado = new PushPerception(JugarTobogan, JugarColumpio, JugarCaballito, JugarBalancin, Reunirse, Correr);

		return USNino;
	}

	// Apenas se nota hasta que pasa de la mitad, y entonces sube muy deprisa
	private CurveFactor CrearNecesidad(UtilitySystem us, string nombre, System.Func<float> ganas, Action atender)
	{
		VariableFactor Ganas = us.CreateVariable(ganas, 0f, 1f);
		SigmoidCurveFactor Curva = us.CreateCurve<SigmoidCurveFactor>(Ganas);
		Curva.GrownRate = 12f;
		Curva.Midpoint = 0.6f;

		FunctionalAction Atender_action = new FunctionalAction();
		Atender_action.onStarted = atender;
		Atender_action.onUpdated = () => Status.Running; // termina cuando se le quitan las ganas
		Atender_action.onStopped = m_Nino.TerminarNecesidad;
		us.CreateAction(nombre, Curva, Atender_action);
		return Curva;
	}

	// Secuencia "¿está libre? -> jugar", igual en todos los juegos
	private SequencerNode CrearJuego(BehaviourTree arbol, string nombre, System.Func<Status> libre, Action jugar, out LeafNode hojaJugar)
	{
		FunctionalAction Libre_action = new FunctionalAction();
		Libre_action.onUpdated = libre;
		LeafNode hojaLibre = arbol.CreateLeafNode(nombre + "Libre", Libre_action);

		hojaJugar = CrearHojaJugar(arbol, "Jugar" + nombre, jugar);
		return arbol.CreateComposite<SequencerNode>(nombre, false, hojaLibre, hojaJugar);
	}

	private LeafNode CrearHojaJugar(BehaviourTree arbol, string nombre, Action jugar)
	{
		FunctionalAction Jugar_action = new FunctionalAction();
		Jugar_action.onStarted = jugar;
		Jugar_action.onUpdated = m_Nino.SeguirJugando;
		Jugar_action.onStopped = m_Nino.LiberarActividad;
		Jugar_action.onPaused = m_Nino.PausarActividad;
		Jugar_action.onUnpaused = m_Nino.ReanudarActividad;
		return arbol.CreateLeafNode(nombre, Jugar_action);
	}
}
