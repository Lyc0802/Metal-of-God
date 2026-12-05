using UnityEngine;
using System.Collections.Generic;

public class CastleWallPlacement : MonoBehaviour
{
    public List<GameObject> walls;
    public GameObject top;
    public GameObject buttress;
    public GameObject battlement;




    [ContextMenu("Generate Walls")]
    public void GenerateWalls()
    {
        ClearWalls();

        for (int dx = 0; dx <= 16; dx++)
        {
            for (int dy = 0; dy <= 9; dy++)
            {
                Vector3 pos = new Vector3(2f + dx * 6f, dy * 6f, -4.5f);

                if(!(dx == 0 || dx == 16) && dy < 8)
                {
                    GameObject wall = walls[Random.Range(0, walls.Count)];
                    Instantiate(wall, pos, Quaternion.identity, transform);
                }
                else if(dx == 0 || dx == 16)
                {
                    for(int ddx = 0; ddx < 2; ddx++)
                    {
                        for(int ddz = 0; ddz < 2; ddz++)
                        {
                            Vector3 npos = pos;
                            npos.x  -= 3f - ddx * 6f;
                            npos.z  -= 2.5f - ddz * 5f;
                            GameObject wall = walls[Random.Range(0, walls.Count)];
                            Instantiate(wall, npos, Quaternion.identity, transform);
                            if(dy == 9)
                            {
                                npos.y += 6f;
                                Instantiate(top, npos, Quaternion.identity, transform);
                                npos.z += ddz * 5f;
                                npos.y += 0.5f;
                                Instantiate(battlement, npos, Quaternion.Euler(0f, 180f * ddz, 0f), transform);

                                npos.z -= ddz * 5f;
                                npos.z += 2.5f;

                                npos.x  -= 3f - ddx * 6f;
                                Instantiate(battlement, npos, Quaternion.Euler(0f, 90f + 180f * ddx, 0f), transform);
                                

                            }
                        }
                    }
                }
                
                
                if (dx %3 ==0 && dx != 0 && dx != 15  && dy < 8)
                {

                    pos.x += 3f;
                    pos.z = 0.5f + 5.2f - 0.6f * dy;
                    Instantiate(buttress, pos, Quaternion.Euler(0f, 180f, 0f), transform);
                    if (dy <= 4)
                    {
                        pos.z -= 2.2f;
                        Instantiate(buttress, pos, Quaternion.Euler(0f, 180f, 0f), transform);
                    }
                }
                
            }
            Vector3 topPos = new Vector3(2f + dx * 6f, 8f * 6f, -4.5f);
            Instantiate(top, topPos, Quaternion.identity, transform);
            topPos.y += 0.5f;
            Instantiate(battlement, topPos, Quaternion.identity, transform);
            topPos.z += 5f;
            Instantiate(battlement, topPos, Quaternion.Euler(0f, -180f, 0f), transform);
        }
        
    }
    [ContextMenu("Clear Walls")]
    public void ClearWalls()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
    }
}