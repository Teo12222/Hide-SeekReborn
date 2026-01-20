using UnityEngine;
using UnityEngine.InputSystem;

public class Shapeshift : MonoBehaviour
{
    private InputAction fire;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Transform castPoint;
    [SerializeField] private float range = 3f;
    [SerializeField] GameObject austronat;
    [SerializeField] GameObject genericItem;
    [SerializeField] GameObject gun;


    void Start()
    {
        fire = playerInput.actions["Attack"];
        // Hide austronat
        // Show a random item with ObjectPointScan script attached.
        // and show other gun (make this spawn/show only on client side)
    }

    private void OnEnable()
    {
        fire.performed += Fired;
        fire.Enable();
        gun.SetActive(true);
    }

    private void OnDisable()
    {
        fire.performed -= Fired;
        fire.Disable();
        gun.SetActive(false);
    }

    void Fired(InputAction.CallbackContext ctx)
    {
        // ray cast forward.
        
        // if it hits an item with the correct tag

        // get the mesh and change the item

        // if it hits anything have a 5 second cooldown
    }
}
