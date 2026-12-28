using System;
using BehaviourAPI.BehaviourTrees;
using BehaviourAPI.Core;
using BehaviourAPI.Core.Actions;
using BehaviourAPI.Core.Perceptions;
using BehaviourAPI.StateMachines;
using BehaviourAPI.StateMachines.StackFSMs;
using BehaviourAPI.UnityToolkit;
using UnityEngine;

public class FSMCamarero : BehaviourRunner
{
    [SerializeField] private Camarero m_Camarero;
    [SerializeField] private Bar m_Bar;
    private PushPerception antonioInteractua;

    protected override void Init()
    {
        m_Camarero = GetComponent<Camarero>();

        base.Init();
    }

    protected override void OnStarted()
    {
        base.OnStarted();
        m_Camarero.AntonioInteractua += () => antonioInteractua.Fire();
    }

    protected override BehaviourGraph CreateGraph()
    {
        StackFSM fsm = new StackFSM();
        BehaviourTree trabajo = CrearTrabajo();

        FunctionalAction enCasa_action = new FunctionalAction(m_Camarero.IrseACasa, m_Camarero.EstarEnCasa, m_Camarero.Parar);
        State enCasa = fsm.CreateState("En casa", enCasa_action);

        SubsystemAction trabajar_action = new SubsystemAction(trabajo, false, ExecutionInterruptOptions.Pause);
        State trabajar = fsm.CreateState("Trabajar en el bar", trabajar_action);

        FunctionalAction hablar_action = new FunctionalAction(m_Camarero.Conversar, m_Camarero.SeguirConversando, m_Camarero.TerminarConversacion);
        State hablando = fsm.CreateState("Hablando con Antonio", hablar_action);

        fsm.CreateTransition("Abre el bar", enCasa, trabajar, new ConditionPerception(m_Bar.BarAbierto), new SimpleAction(m_Camarero.IrAlBar));
        fsm.CreateTransition("Cierra el bar", trabajar, enCasa, new ConditionPerception(() => !m_Bar.BarAbierto()), null, StatusFlags.Finished);

        PushTransition hablar = fsm.CreatePushTransition("Antonio interactua", trabajar, hablando, null, null, StatusFlags.None);
        fsm.CreatePopTransition("Fin del dialogo", hablando, new ConditionPerception(m_Camarero.FinDialogo));

        fsm.SetEntryState(enCasa);
        antonioInteractua = new PushPerception(hablar);
        return fsm;
    }

    private BehaviourTree CrearTrabajo()
    {
        BehaviourTree bt = new BehaviourTree();

        LeafNode atender = bt.CreateLeafNode("Atender cliente", new SubsystemAction(CrearAtenderCliente(), false, ExecutionInterruptOptions.Pause));
        ConditionNode hayCliente = bt.CreateConditionNode("Hay cliente esperando", atender, new ConditionPerception(m_Bar.HayClienteEsperando));

        LeafNode beber = CrearHoja(bt, "Beber agua", m_Camarero.BeberAgua, m_Camarero.SeguirBebiendo);
        ConditionNode tengoSed = bt.CreateConditionNode("Tengo sed", beber, new ConditionPerception(m_Camarero.TengoSed));

        LeafNode recoger = CrearHoja(bt, "Recoger mesa", m_Camarero.RecogerMesa, m_Camarero.SeguirRecogiendo);
        LeafNode llevar = CrearHoja(bt, "Llevar vajilla", m_Camarero.LlevarVajilla, m_Camarero.SeguirLlevando);
        SequencerNode limpiar = bt.CreateComposite<SequencerNode>("Limpiar", false, recoger, llevar);
        ConditionNode hayMesaSucia = bt.CreateConditionNode("Hay mesa sucia", limpiar, new ConditionPerception(m_Bar.HayMesaSucia));

        LeafNode pasear = CrearHoja(bt, "Pasear por el bar", m_Camarero.PasearPorElBar, m_Camarero.SeguirOcioso);
        ConditionNode tengoEnergia = bt.CreateConditionNode("Tengo energia", pasear, new ConditionPerception(m_Camarero.TengoEnergia));

        LeafNode sentarse = CrearHoja(bt, "Sentarse", m_Camarero.Sentarse, m_Camarero.SeguirSentado);
        ConditionNode haySilla = bt.CreateConditionNode("Hay silla libre", sentarse, new ConditionPerception(m_Bar.HaySillaLibre));

        LeafNode esperar = CrearHoja(bt, "Esperar en la barra", m_Camarero.EsperarEnLaBarra, m_Camarero.SeguirEsperando);

        SelectorNode elegir = bt.CreateComposite<SelectorNode>("Elegir tarea", false, hayCliente, tengoSed, hayMesaSucia, tengoEnergia, haySilla, esperar);
        ConditionNode barAbierto = bt.CreateConditionNode("Bar abierto", elegir, new ConditionPerception(m_Bar.BarAbierto));

        LoopUntilNode raiz = bt.CreateDecorator<LoopUntilNode>("Hasta que cierre", barAbierto);
        raiz.TargetStatus = Status.Failure;
        bt.SetRootNode(raiz);
        return bt;
    }

    private BehaviourTree CrearAtenderCliente()
    {
        BehaviourTree bt = new BehaviourTree();

        LeafNode acercarse = CrearHoja(bt, "Acercarse a cliente", m_Camarero.AcercarseACliente, m_Camarero.SeguirConCliente);
        LeafNode comanda = CrearHoja(bt, "Tomar comanda", m_Camarero.TomarComanda, m_Camarero.SeguirConCliente);
        LeafNode preparar = CrearHoja(bt, "Preparar pedido", m_Camarero.PrepararPedido, m_Camarero.SeguirConCliente);
        LeafNode servir = CrearHoja(bt, "Servir pedido", m_Camarero.ServirPedido, m_Camarero.SeguirSirviendo);

        SequencerNode raiz = bt.CreateComposite<SequencerNode>("Atender", false, acercarse, comanda, preparar, servir);
        bt.SetRootNode(raiz);
        return bt;
    }

    private LeafNode CrearHoja(BehaviourTree bt, string nombre, System.Action empezar, Func<Status> seguir)
    {
        return bt.CreateLeafNode(nombre, new FunctionalAction(empezar, seguir, m_Camarero.Parar, m_Camarero.Pausar, m_Camarero.Reanudar));
    }
}
