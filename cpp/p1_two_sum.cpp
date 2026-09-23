#include <iostream>
#include <vector>
#include <unordered_map>

std::vector<int> twoSum(const std::vector<int>& nums, int target) {
    // maps value -> index of where we've seen it
    std::unordered_map<int, int> seen;
    for (int i = 0; i < (int)nums.size(); ++i) {
        int complement = target - nums[i];
        auto it = seen.find(complement);
        if (it != seen.end()) {
            return {it->second, i};
        }
        seen[nums[i]] = i;
    }
    return {};   // no solution found
}

void test(const std::vector<int>& nums, int target) {
    auto result = twoSum(nums, target);
    std::cout << "target " << target << " -> ";
    if (result.empty()) {
        std::cout << "no pair found\n";
    } else {
        std::cout << "indices [" << result[0] << ", " << result[1] << "] "
                  << "(values " << nums[result[0]] << " + " << nums[result[1]] << ")\n";
    }
}

int main() {
    std::vector<int> nums = {2, 7, 11, 15, -3, 8};
    test(nums, 9);    // expect 2 + 7 -> indices 0,1
    test(nums, 5);    // expect -3 + 8 -> indices 4,5
    test(nums, 100);  // expect no pair
    return 0;
}
