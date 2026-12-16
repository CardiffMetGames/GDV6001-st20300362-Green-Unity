using UnityEngine; 
using UnityEditor;
using UnityEditor.SceneManagement;
using System;
using System.Collections.Generic;

public class PlacementEditorWindow: EditorWindow
{
    private const float LargeTreeScale = 1.35f;
    private const float MediumTreeScale = 1f;
    private const float SmallTreeScale = 0.7f;

    private Texture2D noiseMapTexture;
    private GameObject prefab;

    private PlacementGenes genes;  

    private static string GenesSaveName
    {
        get { return $"VegetationWizard_{Application.productName}_{EditorSceneManager.GetActiveScene().name}"; }
        
    }

    private void OnEnable()
    {
        genes = new PlacementGenes();
        genes.density = 0.5f;
        genes.maxHeight = 10f;
        genes.maxSteepness = 90f;
        genes.minSpacing = 8f;

        genes = PlacementGenes.Load(GenesSaveName);
    }

    private void OnDisable()
    {
        PlacementGenes.Save(GenesSaveName, genes);
    }

    [MenuItem("Tools/Plant Placement")]
    public static void ShowWindow()
    {
        GetWindow<PlacementEditorWindow>("Plant Placement");
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();
        noiseMapTexture = (Texture2D) EditorGUILayout.ObjectField("Noise Map Texture", noiseMapTexture, typeof(Texture2D), false);

        if (GUILayout.Button("Generate Noise"))
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null)
            {
                EditorUtility.DisplayDialog("Plant Placement", "No active terrain was found.", "OK");
                return;
            }

            int width = (int)terrain.terrainData.size.x;
            int height = (int)terrain.terrainData.size.z;
            float scale = 5;
            noiseMapTexture = Noise.GetNoiseMap(width, height, scale);
        }

        EditorGUILayout.EndHorizontal();

        genes.maxHeight = EditorGUILayout.Slider("Max Height", genes.maxHeight, 0, 1000);
        genes.maxSteepness = EditorGUILayout.Slider("Max Steepness", genes.maxSteepness, 0, 90);

        genes.density = EditorGUILayout.Slider ("Density", genes.density, 0, 1);
        genes.minSpacing = EditorGUILayout.Slider("Minimum Spacing", genes.minSpacing, 1f, 50f);

        prefab = (GameObject)EditorGUILayout.ObjectField("Object Prefab", prefab, typeof(GameObject), false);

        if (GUILayout.Button("Place Objects"))
        {
            if (Terrain.activeTerrain == null)
            {
                EditorUtility.DisplayDialog("Plant Placement", "No active terrain was found.", "OK");
                return;
            }

            if (noiseMapTexture == null)
            {
                EditorUtility.DisplayDialog("Plant Placement", "Generate a noise map before placing objects.", "OK");
                return;
            }

            if (prefab == null)
            {
                EditorUtility.DisplayDialog("Plant Placement", "Assign an object prefab before placing objects.", "OK");
                return;
            }

            PlaceObjects(Terrain.activeTerrain, noiseMapTexture, prefab, genes);
        }
    }

    public static void PlaceObjects (Terrain terrain, Texture2D noiseMapTexture, GameObject prefab, PlacementGenes genes)
    {
        if (terrain == null || terrain.terrainData == null || noiseMapTexture == null || prefab == null)
        {
            Debug.LogError("Cannot place trees: terrain, noise map, and prefab must all be assigned.");
            return;
        }

        if (!noiseMapTexture.isReadable)
        {
            Debug.LogError("Cannot place trees: the noise map texture must have Read/Write enabled.");
            return;
        }

        float terrainWidth = terrain.terrainData.size.x;
        float terrainLength = terrain.terrainData.size.z;
        float spacing = Mathf.Max(1f, genes.minSpacing);
        float density = Mathf.Clamp01(genes.density);
        int totalTrees = Mathf.RoundToInt((terrainWidth * terrainLength / (spacing * spacing)) * 0.5f * density);
        if (totalTrees == 0)
            return;

        int largeTreeCount = Mathf.CeilToInt(totalTrees * 0.2f);
        int mediumTreeCount = Mathf.RoundToInt(totalTrees * 0.35f);
        int smallTreeCount = Mathf.Max(0, totalTrees - largeTreeCount - mediumTreeCount);
        int candidateAttemptsPerTree = 20;

        Transform parent = new GameObject("PlacedObjects").transform;
        Color[] noisePixels = noiseMapTexture.GetPixels();
        Dictionary<Vector2Int, List<Vector2>> occupiedCells = new Dictionary<Vector2Int, List<Vector2>>();
        List<Vector2> largeTreePositions = new List<Vector2>();

        PlaceTreeTier(
            terrain, prefab, noiseMapTexture, noisePixels, genes, parent, occupiedCells,
            largeTreePositions, largeTreeCount, LargeTreeScale, spacing, terrainWidth, terrainLength,
            candidateAttemptsPerTree, false);
        PlaceTreeTier(
            terrain, prefab, noiseMapTexture, noisePixels, genes, parent, occupiedCells,
            largeTreePositions, mediumTreeCount, MediumTreeScale, spacing, terrainWidth, terrainLength,
            candidateAttemptsPerTree, true);
        PlaceTreeTier(
            terrain, prefab, noiseMapTexture, noisePixels, genes, parent, occupiedCells,
            largeTreePositions, smallTreeCount, SmallTreeScale, spacing, terrainWidth, terrainLength,
            candidateAttemptsPerTree, true);
    }

    private static void PlaceTreeTier(
        Terrain terrain,
        GameObject prefab,
        Texture2D noiseMapTexture,
        Color[] noisePixels,
        PlacementGenes genes,
        Transform parent,
        Dictionary<Vector2Int, List<Vector2>> occupiedCells,
        List<Vector2> largeTreePositions,
        int targetCount,
        float treeScale,
        float spacing,
        float terrainWidth,
        float terrainLength,
        int candidateAttemptsPerTree,
        bool clusterAroundLargeTrees)
    {
        int placedCount = 0;
        int maxAttempts = targetCount * candidateAttemptsPerTree;

        for (int attempt = 0; attempt < maxAttempts && placedCount < targetCount; attempt++)
        {
            Vector2 position;
            if (clusterAroundLargeTrees)
            {
                if (largeTreePositions.Count == 0)
                    break;

                Vector2 anchor = largeTreePositions[UnityEngine.Random.Range(0, largeTreePositions.Count)];
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float radius = UnityEngine.Random.Range(spacing * 1.25f, spacing * 3f);
                position = anchor + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            else
            {
                position = new Vector2(
                    UnityEngine.Random.Range(0f, terrainWidth),
                    UnityEngine.Random.Range(0f, terrainLength));
            }

            if (position.x < 0f || position.x >= terrainWidth || position.y < 0f || position.y >= terrainLength)
                continue;

            if (!TryPlaceTree(
                terrain, prefab, noiseMapTexture, noisePixels, genes, parent,
                occupiedCells, position, treeScale, spacing, terrainWidth, terrainLength))
                continue;

            placedCount++;
            if (!clusterAroundLargeTrees)
                largeTreePositions.Add(position);
        }
    }

    private static bool TryPlaceTree(
        Terrain terrain,
        GameObject prefab,
        Texture2D noiseMapTexture,
        Color[] noisePixels,
        PlacementGenes genes,
        Transform parent,
        Dictionary<Vector2Int, List<Vector2>> occupiedCells,
        Vector2 position,
        float treeScale,
        float spacing,
        float terrainWidth,
        float terrainLength)
    {
        Vector2Int cell = new Vector2Int(
            Mathf.FloorToInt(position.x / spacing),
            Mathf.FloorToInt(position.y / spacing));
        float minDistanceSquared = spacing * spacing;

        for (int x = cell.x - 1; x <= cell.x + 1; x++)
        {
            for (int z = cell.y - 1; z <= cell.y + 1; z++)
            {
                List<Vector2> nearbyPositions;
                if (!occupiedCells.TryGetValue(new Vector2Int(x, z), out nearbyPositions))
                    continue;

                for (int i = 0; i < nearbyPositions.Count; i++)
                {
                    if ((position - nearbyPositions[i]).sqrMagnitude < minDistanceSquared)
                        return false;
                }
            }
        }

        float normalizedX = position.x / terrainWidth;
        float normalizedZ = position.y / terrainLength;
        int pixelX = Mathf.Clamp(Mathf.RoundToInt(normalizedX * (noiseMapTexture.width - 1)), 0, noiseMapTexture.width - 1);
        int pixelZ = Mathf.Clamp(Mathf.RoundToInt(normalizedZ * (noiseMapTexture.height - 1)), 0, noiseMapTexture.height - 1);
        float fitness = Fitness(terrain, noisePixels, noiseMapTexture.width, pixelX, pixelZ, normalizedX, normalizedZ, genes.maxHeight, genes.maxSteepness);
        if (fitness <= 1f - Mathf.Clamp01(genes.density))
            return false;

        float height = terrain.terrainData.GetInterpolatedHeight(normalizedX, normalizedZ);
        Vector3 worldPosition = terrain.transform.position + new Vector3(position.x, height, position.y);
        Quaternion rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        GameObject tree = Instantiate(prefab, worldPosition, rotation);
        tree.transform.SetParent(parent);
        tree.transform.localScale = tree.transform.localScale * treeScale;

        List<Vector2> positionsInCell;
        if (!occupiedCells.TryGetValue(cell, out positionsInCell))
        {
            positionsInCell = new List<Vector2>();
            occupiedCells.Add(cell, positionsInCell);
        }
        positionsInCell.Add(position);
        return true;
    }

    private static float Fitness(
        Terrain terrain,
        Color[] noisePixels,
        int noiseWidth,
        int x,
        int z,
        float normalizedX,
        float normalizedZ,
        float maxHeight,
        float maxSteepness)
    {
        float fitness = noisePixels[z * noiseWidth + x].g;
        fitness += UnityEngine.Random.Range(-0.15f, 0.15f);

        float steepness = terrain.terrainData.GetSteepness(normalizedX, normalizedZ);
        if (steepness > maxSteepness)
            fitness -= 0.7f;

        float height = terrain.terrainData.GetInterpolatedHeight(normalizedX, normalizedZ);
        if (height > maxHeight)
            fitness -= 0.7f;

        return fitness;
    }

    [Serializable]
    public struct PlacementGenes
    {
        public float density;
        public float maxHeight;
        public float maxSteepness;
        public float minSpacing;

        internal static PlacementGenes Load(string saveName)
        {
            PlacementGenes genes;
            string saveData = EditorPrefs.GetString(saveName);

            if (string.IsNullOrEmpty(saveData))
            {
                genes = new PlacementGenes();
                genes.density = 0.5f;
                genes.maxHeight = 10f;
                genes.maxSteepness = 25f;
                genes.minSpacing = 8f;
            }
            else
            {
                genes = JsonUtility.FromJson<PlacementGenes>(saveData);
                if (genes.minSpacing <= 0f)
                    genes.minSpacing = 8f;
            }

            return genes;
        }

        internal static void Save(string saveName, PlacementGenes genes)
        {
            EditorPrefs.SetString(saveName, JsonUtility.ToJson(genes));
        }

    }
}