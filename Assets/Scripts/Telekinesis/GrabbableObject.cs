using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class GrabbableObject : MonoBehaviour
{
    public static event Action<Vector3, float> OnNoiseMade;

    public Rigidbody rb { get; private set; }

    [Header("Distraction Settings")]
    [SerializeField] private float minimumImpactVelocity = 1.5f;
    [SerializeField] private float noiseRadius = 12f;

    private bool isThrown;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public void ArmForThrow()
    {
        isThrown = true;
    }

   private void OnCollisionEnter(Collision collision)
   {
      if (!isThrown)
         return;

      float impactStrength = collision.relativeVelocity.magnitude;

      if (impactStrength < minimumImpactVelocity)
         return;

      isThrown = false;

      // Use the object's position when it lands
      Vector3 landingPosition = transform.position;

      OnNoiseMade?.Invoke(landingPosition, noiseRadius);
   }
}

