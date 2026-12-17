// Unity MCP method body. Run from idle on level ground in Play Mode.
if (!Application.isPlaying) return "Enter Play Mode";
var motor = UnityEngine.Object.FindFirstObjectByType<BON.PlayerLocomotion>();
var input = motor.GetComponent<BON.InputManager>();
var body = motor.GetComponent<Rigidbody>();
var player = motor.GetComponent<BON.PlayerManager>();
if (player.isAirborne || player.isInteracting) return "Wait for idle";
motor.EnterStrafeMode();
var facing = motor.transform.rotation;
var physicsFacing = body.rotation;
var x = input.horizontal;
var y = input.vertical;
var amount = input.moveAmount;
var jump = input.input_Jump;
var sprint = input.flag_Sprint;
try
{
    input.horizontal = 0;
    input.vertical = -.5f;
    input.moveAmount = .5f;
    input.flag_Sprint = false;
    input.input_Jump = true;
    motor.HandleJumping();
    float visual = Quaternion.Angle(facing, motor.transform.rotation);
    float physics = Quaternion.Angle(physicsFacing, body.rotation);
    float forward = Vector3.Dot(body.linearVelocity, facing * Vector3.forward);
    bool pass = motor.isStrafing && visual < .1f && physics < .1f && forward < 0 && body.linearVelocity.y > 0;
    // Keep camera and movement controls neutral after launch for this measurement.
    float deadline = Time.realtimeSinceStartup + 4f;
    float peak = visual;
    int samples = 0;
    UnityEditor.SessionState.SetString("jumpFacing", "running");
    UnityEditor.EditorApplication.CallbackFunction tick = null;
    tick = delegate {
        if (!player || !player.isAirborne || Time.realtimeSinceStartup > deadline)
        {
            UnityEditor.EditorApplication.update -= tick;
            bool landed = player && !player.isAirborne && samples > 0;
            UnityEditor.SessionState.SetString("jumpFacing", (pass && landed && peak < 10f ? "PASS" : "FAIL") +
                " airborne samples=" + samples + " peak heading change=" + peak);
            return;
        }
        peak = Mathf.Max(peak,Vector3.Angle(facing * Vector3.forward,motor.transform.forward));
        samples++;
    };
    UnityEditor.EditorApplication.update += tick;
    return (pass ? "PASS" : "FAIL") + " visual=" + visual + " physics=" + physics + " forward=" + forward + " up=" + body.linearVelocity.y;
}
finally
{
    input.horizontal = x;
    input.vertical = y;
    input.moveAmount = amount;
    input.flag_Sprint = sprint;
    input.input_Jump = jump;
}