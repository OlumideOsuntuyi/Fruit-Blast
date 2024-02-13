using System.Collections;

using UnityEngine;


public class Obstacles : MonoBehaviour
{
    public float xDistance = 20f;     // The distance to move in the x-axis
    public float zDistance = 30f;     // The distance to move in the z-axis
    public float yDistance = 5f;      // The distance to move in the y-axis

    public float moveSpeed = 10f;     // The speed at which the object moves

    int direction = 1;               // 1 represents forward movement, -1 represents reverse movement
    Vector3 startPosition;           // The initial position of the object
    Vector3 distance => startPosition + new Vector3(xDistance, yDistance, zDistance); // The total distance to travel

    float time = 0;                 // Time elapsed for the movement

    void Start()
    {
        startPosition = transform.localPosition;  // Set the starting position to the current object's position
    }

    // Update is called once per frame
    void Update()
    {
        time += Time.deltaTime * direction;  // Update time based on the direction

        if (time < 0)
        {
            direction = 1;  // If time goes below 0, change direction to forward
        }
        else if (time > moveSpeed)
        {
            direction = -1; // If time exceeds moveSpeed, change direction to reverse
        }

        // Use Vector3.Lerp to move the object back and forth between -distance and distance
        transform.localPosition = Vector3.Lerp(-1 * distance, distance, time / moveSpeed);
    }
}
