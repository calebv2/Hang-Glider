using UnityEngine;
using System.Linq;
#if QUEST
using Il2CppAlta.Networking;
using Il2CppAlta.Inventory;
#else
using Alta.Networking;
using Alta.Inventory;
#endif
namespace HangGlider {
public partial class Glider : MonoBehaviour
	{
		private static readonly Vector3 noseLocalAxis = Vector3.forward;

		private static readonly Vector3 wingLocalAxis = Vector3.right;

		private static float bankSign = 1f;

		private static float cruiseSpeed = 8f;

		private static float maxAirspeed = 35f;

		private static float diveAccel = 14f;

		private static float climbCost = 3f;

		private static float drag = 0.12f;

		private static float levelSinkRate = 1.5f;

		private static float maxSideSpeed = 15f;

		private static float entryResponse = 1.2f;

		private static float steerResponse = 7f;

		private static float entryTime = 1.5f;

		private static readonly Vector3 upLocalAxis = Vector3.up;

		private static float minAirspeed = 2f;

		private static float recoverAccel = 4f;

		private static float lowSpeedSink = 6f;

		private static float uprightLimit = 0.1f;

		private static float stallLossRate = 2.5f;

		private static float angSpeedLimit = 240f;

		private static float angAccelLimit = 1500f;

		private static float jerkLossRate = 3f;

		private Quaternion lastRotation;

		private Vector3 smoothAngVel;

		private float airspeed;

#if !QUEST
		[GetComponent]
#endif
		public Pickup pickup;

		internal static Glider activeGlider;
#if !QUEST
        internal System.Collections.Generic.List<Player> DeferredUnloads;
#endif
        private NetworkEntity trackedEntity;
        private bool removedWhileHeld, localHandRemoved, removedDuringGlide;
        private RigidbodyInterpolation? freeInterpolation;
        private bool freeDetectCollisions;
        private PickupDock storedDock;
        private Vector3 storedPosition, storedScale;
        private Quaternion storedRotation;
        private bool reportedDockCorrection;

		private bool _isGliding;

		private float glideTime;

		internal Vector3 glideVelocity;

		private bool rotationPrimed;

        internal bool CanFly
        {
            get
            {
#if QUEST
                var owner = PlayerController.Current?.TryCast<SmoothLocomotionPlayerController>();
#else
                var owner=PlayerController.Current as SmoothLocomotionPlayerController;
#endif
                var loco=Core.localSmoothLocomotion;
                if(pickup==null||pickup.Entity==null||pickup.Entity.IsBeingDestroyed||pickup.IsDocked||loco==null||owner==null||owner.SmoothLocomotion!=loco||!owner.IsAlive||owner.IsDowned||!loco.IsEnabled)return false;
                bool left=false,right=false;
                foreach(var hand in pickup.Interactors)
                {
                    if(hand==null||!hand.IsLocal||hand.Controller==null||hand.Controller.PlayerController!=owner||hand.InteractingWith!=pickup)continue;
                    if(loco.LeftHand!=null&&hand.Controller==loco.LeftHand.Controller)left=true;
                    if(loco.RightHand!=null&&hand.Controller==loco.RightHand.Controller)right=true;
                }
                return left&&right;
            }
        }

		private static SmoothLocomotion locomotion => Core.localSmoothLocomotion;

		internal bool isGliding
		{
			get
			{
				return _isGliding;
			}
			set
			{
				if (_isGliding == value)
				{
					return;
				}
				_isGliding = value;
				if (!(locomotion == null))
				{
					if (value)
					{
						glideVelocity = locomotion.velocity;
						airspeed = Mathf.Clamp(glideVelocity.magnitude, cruiseSpeed, maxAirspeed);
						glideTime = 0f;
						smoothAngVel = Vector3.zero;
						lastRotation = Quaternion.identity;
					}
					else
					{
						locomotion.velocity = glideVelocity;
						glideVelocity = Vector3.zero;
					}
				}
			}
		}

		private void OnEnable()
		{
            if(pickup==null)pickup=GetComponent<Pickup>();
            if(pickup==null)return;
#if QUEST
            SubscribeQuestEvents();
#else
			pickup.InteractionStarted += InteractionStarted;
			pickup.InteractionEnded += InteractionEnded;
            pickup.Docked += Docked;
            pickup.Undocked += Undocked;
            trackedEntity = GetComponent<NetworkEntity>();
            if (trackedEntity != null) trackedEntity.DestroyedByScene += RemovedByScene;
#endif
		}

		private void OnDisable()
		{
            if(pickup==null)return;
#if QUEST
            UnsubscribeQuestEvents();
#else
			pickup.InteractionStarted -= InteractionStarted;
			pickup.InteractionEnded -= InteractionEnded;
            pickup.Docked -= Docked;
            pickup.Undocked -= Undocked;
            if (trackedEntity != null) trackedEntity.DestroyedByScene -= RemovedByScene;
#endif
            trackedEntity = null;
            storedDock = null;
            ResetFlight();
		}

        void FixedUpdate()
        {
            if (pickup == null) return;
            var body = pickup.Rigidbody;
            if (body == null) return;
            if (pickup.IsDocked)
            {
                ApplyStoredPhysics(body);
                return;
            }
            RestoreFreePhysics(body);
            // Restore predictive contacts once the loose body is simulating again.
            if (!body.isKinematic && body.collisionDetectionMode == CollisionDetectionMode.Discrete
                && !body.IsSleeping() && !pickup.IsInteractedWith)
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        void Docked(Interactor hand,Pickup item,PickupDock dock)
        {
            ResetFlight();
            if (item.Rigidbody != null) ApplyStoredPhysics(item.Rigidbody);
        }

        void ApplyStoredPhysics(Rigidbody body)
        {
            if (!freeInterpolation.HasValue)
            {
                freeInterpolation = body.interpolation;
                freeDetectCollisions = body.detectCollisions;
            }
            if (body.detectCollisions) body.detectCollisions = false;
            // Follow native snap point movement without interpolating a free body.
            if (body.interpolation != RigidbodyInterpolation.None) body.interpolation = RigidbodyInterpolation.None;
            if (body.isKinematic) return;
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
        }

        void Undocked(Interactor hand, Pickup item, PickupDock dock)
        {
            GliderStorage.Report?.Invoke("HANG_GLIDER_STORAGE_UNDOCK entity=" + item.Entity.Identifier + " hand=" + (hand != null));
            RestoreFreePhysics(item.Rigidbody);
        }

        void RestoreFreePhysics(Rigidbody body)
        {
            if (freeInterpolation.HasValue && body != null)
            {
                body.interpolation = freeInterpolation.Value;
                body.detectCollisions = freeDetectCollisions;
            }
            freeInterpolation = null;
            storedDock = null;
        }

        void LateUpdate()
        {
            if (pickup == null) return;
            var dock = pickup.Dock;
            if (dock == null || dock.DockedPickup != pickup || dock.SnapPoint == null || pickup.Item == null)
            {
                storedDock = null;
                return;
            }

            var snap = dock.SnapPoint;
            var root = pickup.transform;
            if (storedDock == dock && root.parent == snap && root.localPosition == storedPosition &&
                root.localRotation == storedRotation && root.localScale == storedScale) return;

            // Ask ATT for the target again when anything changes, including a
            // legitimate dock content refresh or a transfer to another slot.
            dock.GetPositioning(pickup.Item, pickup, dock.IsScaling(pickup), out storedPosition, out storedRotation, out storedScale);
            if (storedDock != dock)
            {
                storedDock = dock;
                reportedDockCorrection = false;
                GliderStorage.Report?.Invoke("HANG_GLIDER_STORAGE_DOCK entity=" + pickup.Entity.Identifier + " slot=" + dock.name);
            }

            bool detached = root.parent != snap;
            if (!detached && root.localPosition == storedPosition && root.localRotation == storedRotation && root.localScale == storedScale) return;
            if (detached) root.SetParent(snap, false);
            root.localPosition = storedPosition;
            root.localRotation = storedRotation;
            root.localScale = storedScale;
            if (!reportedDockCorrection)
            {
                reportedDockCorrection = true;
                GliderStorage.Report?.Invoke("HANG_GLIDER_STORAGE_CORRECTED entity=" + pickup.Entity.Identifier + " detached=" + detached);
            }
        }
        void ResetFlight()
        {
            if(activeGlider==this)activeGlider=null;
            _isGliding=false;glideVelocity=Vector3.zero;smoothAngVel=Vector3.zero;
            airspeed=0;glideTime=0;rotationPrimed=false;
        }

		private void InteractionStarted(Interactable interactable, Interactor interactor)
		{
			if (interactor.IsLocal)
			{
				activeGlider = this;
			}
		}

		private void InteractionEnded(Interactable interactable, Interactor interactor)
		{
            if (trackedEntity != null && trackedEntity.IsBeingDestroyed)
            {
                removedWhileHeld = true;
                localHandRemoved |= interactor != null && interactor.IsLocal;
                removedDuringGlide |= _isGliding;
            }
			if (!CanFly && activeGlider == this)
			{
                if(pickup!=null&&!pickup.IsDocked)isGliding=false;
                ResetFlight();
			}
		}

        private void RemovedByScene(NetworkEntity entity, bool isUnload)
        {
            if (removedWhileHeld)
                MelonLoader.MelonLogger.Msg("HANG_GLIDER_HELD_REMOVED entity=" + entity.Identifier + " unload=" + isUnload
                    + " localHand=" + localHandRemoved + " gliding=" + removedDuringGlide);
#if !QUEST
            DeferredUnloads = null;
#endif
            removedWhileHeld = localHandRemoved = removedDuringGlide = false;
        }

		private void UpdateGlide(SmoothLocomotion loco)
		{
			float deltaTime = Time.deltaTime;
			if (!(deltaTime <= 0f))
			{
				Vector3 normalized = base.transform.TransformDirection(noseLocalAxis).normalized;
				Vector3 vector = base.transform.TransformDirection(wingLocalAxis);
				Vector3 lhs = base.transform.TransformDirection(upLocalAxis);
				float y = normalized.y;
				Quaternion rotation = base.transform.rotation;
				if (!rotationPrimed)
				{
					lastRotation = rotation;
					rotationPrimed = true;
				}
				(rotation * Quaternion.Inverse(lastRotation)).ToAngleAxis(out var angle, out var axis);
				if (angle > 180f)
				{
					angle -= 360f;
				}
				Vector3 b = ((Mathf.Abs(angle) < 0.001f) ? Vector3.zero : (axis.normalized * (angle / deltaTime)));
				lastRotation = rotation;
				Vector3 vector2 = smoothAngVel;
				smoothAngVel = Vector3.Lerp(smoothAngVel, b, 1f - Mathf.Exp(-20f * deltaTime));
				float magnitude = smoothAngVel.magnitude;
				float num = (smoothAngVel - vector2).magnitude / deltaTime;
				float num2 = Mathf.Max(0f, magnitude / angSpeedLimit - 1f) + Mathf.Max(0f, num / angAccelLimit - 1f);
				float value = Vector3.Dot(lhs, Vector3.up);
				float num3 = Mathf.InverseLerp(uprightLimit, uprightLimit - 0.4f, value);
				float num4 = ((y < 0f) ? ((0f - y) * diveAccel * (1f - num3)) : ((0f - y) * climbCost));
				airspeed += num4 * deltaTime;
				if (airspeed > cruiseSpeed)
				{
					airspeed -= (airspeed - cruiseSpeed) * drag * deltaTime;
				}
				else
				{
					airspeed = Mathf.MoveTowards(airspeed, cruiseSpeed, recoverAccel * (1f - num3) * deltaTime);
				}
				float num5 = Mathf.Clamp01((num3 * stallLossRate + num2 * jerkLossRate) * deltaTime);
				airspeed -= (airspeed - minAirspeed) * num5;
				airspeed = Mathf.Clamp(airspeed, minAirspeed, maxAirspeed);
				float num6 = Mathf.InverseLerp(cruiseSpeed, maxAirspeed, airspeed);
				float num7 = Mathf.InverseLerp(cruiseSpeed, minAirspeed, airspeed);
				Vector3 b2 = normalized * airspeed;
				if (y > 0f)
				{
					b2.y *= num6;
				}
				b2.y -= levelSinkRate * (1f - num6);
				b2.y -= lowSpeedSink * num7;
				Vector3 vector3 = Vector3.ProjectOnPlane(normalized, Vector3.up);
				float num8 = 0f;
				if (vector3.sqrMagnitude > 0.0001f)
				{
					Vector3 vector4 = Vector3.Cross(Vector3.up, vector3.normalized);
					num8 = Mathf.Clamp((0f - vector.y) / 0.5f, -1f, 1f) * bankSign;
					b2 += vector4 * (num8 * maxSideSpeed);
				}
				glideTime += deltaTime;
				float num9 = Mathf.Lerp(entryResponse, steerResponse, Mathf.Clamp01(glideTime / entryTime));
				glideVelocity = Vector3.Lerp(glideVelocity, b2, 1f - Mathf.Exp((0f - num9) * deltaTime));
				loco.TreatAsGrounded();
			}
		}

		private void Update()
		{
            if (NetworkSceneManager.IsServer)
            {
#if !QUEST
                if (DeferredUnloads != null) GliderVisibility.Reconcile(this);
#endif
                return;
            }
            if (locomotion == null || (activeGlider != this && (pickup == null || !pickup.IsInteractedWith))) return;
            if (!CanFly)
            {
                if (activeGlider == this) ResetFlight();
                return;
            }
            // ATT can restore both hand links after the last InteractionStarted
            // event has run, including on a newly streamed instance.
            activeGlider = this;
			if (isGliding)
			{
				if (locomotion.IsGrounded)
				{
					isGliding = false;
				}
				else
				{
					UpdateGlide(locomotion);
				}
			}
			else if (Core.IsFalling)
			{
				isGliding = true;
			}
		}
	}
}


