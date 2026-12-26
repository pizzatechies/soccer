# Builds and tests the game rules without Unreal, under the same language rules Unreal uses.
# On the PC, Unreal's own build tool compiles the same folders; this file is only for the command line.
cmake_minimum_required(VERSION 3.20)
project(SwerveFC LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
if(NOT CMAKE_BUILD_TYPE)
  set(CMAKE_BUILD_TYPE Release)
endif()
add_compile_options(-fno-exceptions -fno-rtti -Wall -Wextra -Wshadow -Werror)

file(GLOB_RECURSE CORE_SOURCES CONFIGURE_DEPENDS Source/SwerveCore/Private/*.cpp)
add_library(SwerveCore STATIC ${CORE_SOURCES})
target_include_directories(SwerveCore PUBLIC Source/SwerveCore/Public)

# The tests register themselves, so they go straight into the program: a library would drop them.
file(GLOB_RECURSE TEST_SOURCES CONFIGURE_DEPENDS Source/SwerveCoreTests/Private/*.cpp)
add_executable(run_tests ${TEST_SOURCES} tools/run_tests.cpp)
target_include_directories(run_tests PRIVATE Source/SwerveCoreTests/Public)
target_compile_definitions(run_tests PRIVATE SW_FIXTURE_DIR="${CMAKE_CURRENT_SOURCE_DIR}/Tests/Golden")
target_link_libraries(run_tests PRIVATE SwerveCore)

# Unreal merges source files into large units; one single unit is the strictest version of that.
set_target_properties(SwerveCore run_tests PROPERTIES UNITY_BUILD_BATCH_SIZE 0)
