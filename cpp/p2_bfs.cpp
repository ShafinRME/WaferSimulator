#include <iostream>
#include <vector>
#include <queue>
#include <unordered_map>

// Adjacency list: node -> list of neighbors
using Graph = std::unordered_map<int, std::vector<int>>;

std::unordered_map<int, int> bfsDistances(const Graph& graph, int start) {
    std::unordered_map<int, int> dist;
    std::queue<int> q;

    dist[start] = 0;
    q.push(start);

    while (!q.empty()) {
        int current = q.front();
        q.pop();

        auto it = graph.find(current);
        if (it == graph.end()) continue;

        for (int neighbor : it->second) {
            if (dist.find(neighbor) == dist.end()) {   // not visited yet
                dist[neighbor] = dist[current] + 1;
                q.push(neighbor);
            }
        }
    }
    return dist;
}

int main() {
    // A small network: 1 -- 2 -- 3 -- 5
    //                    \       /
    //                     4 ----
    Graph graph = {
        {1, {2, 4}},
        {2, {1, 3}},
        {3, {2, 5}},
        {4, {1, 5}},
        {5, {3, 4}}
    };

    auto distances = bfsDistances(graph, 1);

    std::cout << "Shortest hop count from node 1:\n";
    for (int node = 1; node <= 5; ++node) {
        std::cout << "  to " << node << ": " << distances[node] << " hop(s)\n";
    }
    return 0;
}
